# S3-02 — Conectar los sensores con la energía y los efectos sobre el entorno — Implementation Plan

**Goal:** Que cada escaneo de sensor tenga consecuencias reales: descontar energía del vehículo, sumar atención (Atracción y Área de Atracción) y sumar reacción en los Interesados, una sola vez por escaneo, sin modificar internamente esos sistemas y sin que los sensores cambien cuando lleguen los sistemas definitivos de atención y reacción (S4/S5).

**Architecture (decisión resuelta: conexión única central):** un gestor `SensorEffectsManager` recibe el evento "escaneo completado" de cada sensor (`SensorBase.ScanEffectsRegistered`, emitido una vez por escaneo al registrar la instantánea `RegisteredEffects` de S3-01) y aplica los efectos leyendo las tablas de configuración (JSON de S3-01) a través de tres puertos:

| Puerto | Responsabilidad | Implementación en S3-02 |
|---|---|---|
| `IVehicleEnergySource` | Ratio de consumo actual y descuento de energía | `VehicleEnergySensorAdapter` sobre `VehicleEnergyController` (S2-03) |
| `IEnvironmentAttention` | Atracción del vehículo y Área de Atracción | `ProvisionalEnvironmentAttention` (registro provisional) |
| `IEnemyReaction` | Reacción de los Interesados hacia el vehículo | `ProvisionalEnemyReaction` (registro provisional) |

Los sistemas definitivos de S4/S5 solo tienen que implementar `IEnvironmentAttention` / `IEnemyReaction` en un `MonoBehaviour`: el gestor los prefiere sobre los provisionales al resolver dependencias (o se asignan en el Inspector). Ni los sensores ni el gestor cambian.

**Tech Stack:** Unity 6 (6000.0.83f1), C#, NUnit (EditMode), IMGUI para el diagnóstico.

**Spec:** HU S3-02 (Épica M-03), GDD 16.8.1 (Energía), 16.3 (Atracción), 16.4 (Reacción), 16.8.3 (Sensores).

---

## Reglas y decisiones

- **Energía (Escenario 1):** «Consumo X% durante N s» = durante N segundos se suma al consumo `X% × Ratio de consumo actual` (u/s). El ratio de referencia es `VehicleEnergySettings.BaseConsumptionRate` (3 u/s, GDD 16.8.1) y se toma al aplicar el escaneo. El descuento se reparte en el tiempo (`Tick`) de forma independiente del framerate.
  - Izquierdo 100% × 3 × 1 s = 3 u · Frente 20% × 3 × 1 s = 0.6 u · Derecho 10% × 3 × 5 s = 1.5 u · Trasero 40% × 3 × 3 s = 3.6 u.
- **Sin modificar internamente la energía:** `VehicleEnergyController` solo gana un punto de entrada aditivo `ConsumeExternal(amount)`; el drenaje por marcha (`ConsumeStep`/`Update`) no cambia. La energía nunca baja de 0.
- **Atención (Escenario 2) y Área:** `IncreaseAttraction(+%)` y `ModifyAttractionArea(+%, duración)` en el puerto de atención (el Área forma parte del sistema de Atracción, GDD 16.3).
- **Reacción (Escenario 3):** `IncreaseReaction(+%)` en el puerto de reacción, dirigido a los Interesados del Área del vehículo.
- **Efectos con valor 0** (Frente: Reacción y Área) no llaman al puerto y se muestran como «Sin modificación».
- **Unicidad (Regla 2):** el gestor guarda los pares `(tipo de sensor, scanId)` aplicados; una segunda entrega del mismo escaneo se ignora. Las actualizaciones de información (p. ej. 40 fps del Trasero) no vuelven a aplicar efectos.
- **Cancelación:** los efectos se aplican al completarse el minijuego. Un escaneo cancelado después ya pagó su consumo; uno cancelado antes del minijuego nunca emite el evento (S3-05).
- **Robustez:** un consumidor que lance una excepción no rompe el flujo del sensor (el evento se invoca protegido).
- **Fuera de alcance:** reglas definitivas de Atracción/Reacción (S4/S5), deshabilitar sensores con energía 0 (GDD 16.8.1), minijuegos concretos, cableado en `SampleScene`.

## File Structure

| Path | Acción | Responsabilidad |
|---|---|---|
| `Assets/Scripts/Sensors/SensorBase.cs` | Modify | Evento `ScanEffectsRegistered` emitido una vez por escaneo. |
| `Assets/Scripts/Sensors/IVehicleEnergySource.cs` | Create | Puerto de energía. |
| `Assets/Scripts/Sensors/IEnvironmentAttention.cs` | Create | Puerto de atención (Atracción + Área). |
| `Assets/Scripts/Sensors/IEnemyReaction.cs` | Create | Puerto de reacción. |
| `Assets/Scripts/Sensors/VehicleEnergySensorAdapter.cs` | Create | Adaptador del puerto de energía sobre `VehicleEnergyController`. |
| `Assets/Scripts/Sensors/ProvisionalEnvironmentAttention.cs` | Create | Atención provisional: acumula lo sumado y expira modificadores de Área. |
| `Assets/Scripts/Sensors/ProvisionalEnemyReaction.cs` | Create | Reacción provisional: acumula lo sumado. |
| `Assets/Scripts/Sensors/SensorImpactRecord.cs` | Create | Resultado aplicado de un escaneo (energía consumida, atención, reacción, área). |
| `Assets/Scripts/Sensors/SensorEffectsManager.cs` | Create | Gestor central: suscripción, unicidad, aplicación y consumo temporizado. |
| `Assets/Scripts/Vehicle/VehicleEnergyController.cs` | Modify | `ConsumeExternal(amount)` aditivo. |
| `Assets/Scripts/Sensors/SensorDiagnosticView.cs` | Modify | Sección «Impacto aplicado (S3-02)» y totales (Escenario 5). |
| `Assets/Scripts/Sensors/SensorVerification.cs` | Modify | Aviso actualizado cuando no hay gestor conectado. |
| `Assets/Tests/Editor/SensorEffectsTestDoubles.cs` | Create | Dobles de prueba de los tres puertos. |
| `Assets/Tests/Editor/SensorEffectsManagerTests.cs` | Create | Escenarios 1–4 y reglas de negocio. |
| `Assets/Tests/Editor/SensorDiagnosticViewTests.cs` | Modify | Escenario 5 y aviso actualizado. |
| `Assets/Tests/Editor/VehicleEnergyControllerTests.cs` | Modify | `ConsumeExternal` sin regresión del consumo por marcha. |

## Tasks

- [ ] Evento `ScanEffectsRegistered` en `SensorBase` (protegido contra excepciones de consumidores).
- [ ] Puertos, adaptador de energía y sistemas provisionales.
- [ ] `SensorEffectsManager`: `Bind`, `ResolveDependencies`, `ApplyScanEffects`, `Tick`, registros por sensor y totales.
- [ ] `VehicleEnergyController.ConsumeExternal`.
- [ ] Vista de diagnóstico con energía consumida, atención, reacción y área sumadas.
- [ ] Pruebas EditMode y suite completa en verde.

## Verificación en Play Mode

Agregar `SensorDiagnosticView` a cualquier GameObject de la escena (p. ej. el vehículo). En Play Mode resuelve o crea `VehicleSensorController` y `SensorEffectsManager`; el gestor encuentra `VehicleEnergyController` y usa los sistemas provisionales si no hay definitivos. Con **Completar Minijuego** la ventana (F8) muestra la energía consumida, la atención, la reacción y el área sumadas del escaneo.

## Review Focus

1. Un mismo escaneo entregado dos veces (o re-suscripción del gestor) no duplica efectos.
2. El consumo por marcha de S2-03 sigue idéntico; `ConsumeExternal` ignora cantidades no positivas y no baja de 0.
3. Frente no llama a reacción ni área (0% = Sin modificación).
4. Un sistema definitivo de atención/reacción en escena tiene prioridad sobre el provisional sin tocar sensores ni gestor.
