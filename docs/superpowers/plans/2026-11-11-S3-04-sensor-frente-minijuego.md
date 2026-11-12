# S3-04 — Operar el minijuego y el trazado del Sensor Frente — Implementation Plan

**Goal:** En la pantalla del Sensor Frente, mantener pulsado un botón hace avanzar un indicador de distancia (38 m/s, hasta 200 m) y dibuja en tiempo real una línea punteada por oruga. Cada línea se detiene en el primer obstáculo a la altura del suelo y se marca con una X roja; si recorre toda la distancia sin chocar se marca con una palomita verde. Los obstáculos elevados no se detectan.

**Architecture:**

- `FrontTrackDetector` (en `Rover_Vehicle`): un punto de origen por oruga en el frente del vehículo y una hitbox baja (cerca del suelo) que se lanza solo hacia adelante con `Physics.BoxCastAll`. Ignora los colliders del propio vehículo, los triggers y los que ya se solapan al inicio. Al ser baja no ve obstáculos elevados, y al no mirar hacia abajo no ve huecos ni desniveles.
- `FrontSensorMinigame : ISensorMinigame` (en la pantalla del Frente, contrato de S3-03): botón sostenido. Mientras se mantiene, la distancia sube `distanceIncrementRate × dt` hasta `maxDistance` (JSON del Sensor Frente, S3-01) y cada oruga avanza de forma independiente hasta su primer obstáculo. Al soltar (o al llegar a 200 m) el minijuego se resuelve con la distancia alcanzada → `FrontSensor.NotifyMinigameCompleted(distancia)`.
- `FrontSensorScreenView`: dibuja en la pantalla 3D el indicador de distancia, las dos líneas punteadas, las marcas X / ✓ y el botón «MANTENER PULSADO» (que se ilumina mientras se sostiene).
- Pantalla provisional del Frente (`ProvisionalSensorScreens`): usa el minijuego real en lugar del provisional de S3-03.
- `ProvisionalFrontObstacles` (cabina de pruebas, solo en Play): un pórtico elevado a 25 m sobre ambas orugas (no se detecta), una roca a 60 m frente a la oruga izquierda y otra a 130 m frente a la derecha.

**Spec:** HU S3-04 (Épica M-03), GDD 16.8.3 — Sensor Frente.

---

## Reglas y decisiones

| Regla / escenario | Implementación |
|---|---|
| E1 / R3 — indicador continuo hasta 200 m | `distancia += 38 m/s × dt` cada frame mientras se sostiene, con tope en `maxDistance` (200). Ritmo y tope salen del JSON del Sensor Frente. |
| E2 — dos líneas independientes | Una traza por oruga, cada una con su propio cast; se dibujan mientras se sostiene el botón. |
| E3 / R4 — X en el primer obstáculo, ✓ si recorre todo | La traza se detiene en el obstáculo más cercano (X roja). Al terminar el trazado (soltar o llegar a 200 m) las que no chocaron reciben ✓ verde. |
| E4 / R2 — solo a la altura del suelo | Hitbox de 0.05 m a 0.35 m sobre el suelo. Las superficies inclinadas tipo suelo (normal hacia arriba) se ignoran. |
| R1 — solo hacia adelante | El cast sale del frente del vehículo en su eje +Z; nada detrás ni a los lados. |

- **Fin del minijuego:** al soltar el botón (o al llegar al máximo) el minijuego queda resuelto y se inicia el escaneo del Sensor Frente con esa distancia (S3-01/S3-02 aplican duración y efectos). Un clic sin avance (0 m) no cuenta y se reinicia el intento.
- **El trazado queda visible** en la pantalla después de resolver; se borra al empezar un intento nuevo.
- **Fuera de alcance (S3-05):** duración de +3 s, cancelación por nueva pulsación, efectos sobre el entorno.

## File Structure

| Path | Acción |
|---|---|
| `Assets/Scripts/Sensors/FrontTrackDetector.cs` | Create |
| `Assets/Scripts/Sensors/FrontSensorMinigame.cs` | Create |
| `Assets/Scripts/Sensors/FrontSensorScreenView.cs` | Create |
| `Assets/Scripts/Debug/ProvisionalSensorScreens.cs` | Modify — panel del Frente |
| `Assets/Scripts/Debug/ProvisionalFrontObstacles.cs` | Create |
| `Assets/Scripts/Debug/CabinTestRig.cs` | Modify — crea los obstáculos en Play |
| `Assets/Scenes/SampleScene.unity` | Modify — `FrontTrackDetector` en `Rover_Vehicle` |
| `Assets/Tests/Editor/FrontSensorMinigameTests.cs` | Create |
| `Assets/Tests/Editor/SensorScreenAccessTests.cs` | Modify — el Frente ya no usa el minijuego provisional |

## Verificación en Play Mode

1. Play, clic en la pantalla del Frente: aparece el botón «MANTENER PULSADO».
2. Mantenerlo: la distancia sube y las dos líneas crecen; el pórtico a 25 m no detiene ninguna línea.
3. Soltar en ~100 m: izquierda con X a 60 m, derecha con ✓. Repetir hasta 200 m: derecha con X a 130 m.
4. La pantalla pasa a «Escaneando …» (duración de S3-01) y se aplican los efectos de S3-02.
