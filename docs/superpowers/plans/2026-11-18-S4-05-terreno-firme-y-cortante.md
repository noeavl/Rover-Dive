# S4-05 — Terreno firme y cortante — Implementation Plan

**Goal:** Un único definidor de qué es terreno firme, qué es barranco y qué es roca obstructora, compartido por el filo físico del mundo y la línea de terreno firme de los sensores. Lo que se dibuja es lo que mata.

**Spec:** HU S4-05 (Épica M-04). GDD: Mecánicas y sistemas (la caída), Reto y recompensa, Éxito, 16.8.3 (línea de terreno firme). Rama `feature/S4-05-terreno-firme-y-cortante`, base `main`.

## Architecture

- `TerrainRules` + `TerrainRulesLoader` (`Assets/Scripts/Terrain/TerrainRules.cs`): umbral de barranco (`cliffDropThreshold`, referencia **1 m**), altura y profundidad del sondeo. Se leen de `StreamingAssets/Config/Vehicle/Terreno.json` al iniciar la partida: se recalibran sin recompilar, igual que los JSON de los sensores (S3-01). Si el JSON falta o está corrupto se usan los valores por defecto. Los valores imposibles se sanean.
- `TerrainGround` (`TerrainGround.cs`): **el único definidor**. `Classify(vehicle, localX, localZ)` sondea con un rayo vertical y devuelve `Firm` o `Cliff`. Es barranco si no hay suelo o si el desnivel bajo la base del vehículo es **igual o mayor** al umbral (holgura de 1 mm para errores de coma flotante). No cuentan como suelo los colliders del propio vehículo, los triggers ni los cuerpos dinámicos (p. ej. el foco colgante).
- `LateralTerrainScanner` (Izquierdo) y `RearTerrainScanner` (Trasero): pierden su `dropThreshold`, `probeHeight` y `probeDepth` propios (0.75 m cada uno) y delegan `IsFirmGround` en `TerrainGround`. `DropThreshold` expone el umbral compartido. No cambia la detección ni el dibujo de la línea (S3).
- `VehicleTerrainGuard` (en `Rover_Vehicle`): en cada `FixedUpdate` clasifica el suelo bajo el **centro del vehículo**, el mismo origen desde el que miden los sensores. Si es barranco, el vehículo queda destruido una sola vez:
  - fin del control: marcha N, `VehicleMovementController` y `CabinCameraLook` desactivados, Rigidbody cinemático;
  - feedback: estruendo, desvanecimiento del ambiente y el motor, y sacudida de cámara;
  - evento `Destroyed` para que S4-08 decida a dónde vuelve el jugador.
- `TerrainObstacle`: marca una roca obstructora. Es estática (si tiene Rigidbody dinámico se vuelve cinemático), así que la física detiene al vehículo, que puede retroceder o rodearla. El guard dispara el sonido de **Impacto** con 0.5 s de enfriamiento y el evento `ObstacleHit`. No suma Atracción ni Reacción (decisión de PM; queda para S5).
- `CabinAudioController.PlayImpact()` / `PlayCrash()`: usan `impactClip` y `crashClip` si están asignados. Si no, usan los clips provisionales sintetizados de `TerrainAudioPlaceholders`, porque `Assets/Audio/SFX` está vacío.

## Decisiones

- **Dónde empieza la caída:** cuando el centro del vehículo cruza la línea, no su defensa. La línea se mide desde ese mismo centro, así que "antes de la línea hay suelo, cruzándola hay caída" se cumple punto por punto (pruebas del Escenario 5).
- **Umbral 1 m (antes 0.75 m por sensor):** escalón de 0.5 m firme, desnivel de 1 m barranco, igual que ya validaban las pruebas de S3-06 y S3-08.
- **El vehículo destruido no cae visualmente:** se congela en el filo con sacudida y estruendo. La animación de caída y el reinicio quedan para S4-08.

## Fuera de alcance

- Mapas y colocación de barrancos y rocas (S4-06, S4-07). `SampleScene` no tiene barranco cercano: el filo más próximo es el borde del suelo de 300 × 300 m.
- Reinicio tras la destrucción (S4-08).
- Subir escalones hacia arriba: la carrocería es una caja sin inclinación (S2-02) y un escalón ascendente la detiene como una pared.

## Verificación

- `Assets/Tests/Editor/TerrainRulesTests.cs` (13) y `VehicleTerrainGuardTests.cs` (11): Escenarios 1–7 con física simulada (`Physics.Simulate`), coincidencia línea↔filo para los dos sensores, umbral compartido y JSON.
- Suite EditMode completa: 493/495. Las 2 fallas (`SampleSceneHierarchyTests` Scenario1/Scenario6 de movimiento) ya fallan igual en `main`.
