# S3-03 — Acceder a las pantallas de los sensores desde la cabina — Implementation Plan

**Goal:** Que el jugador apunte con la mira a la pantalla de un sensor, haga clic, la vista se acerque suavemente y el cursor quede libre para el minijuego; que la navegación entre paredes quede suspendida mientras está en la pantalla, y que un botón inferior siempre visible lo devuelva a la pared sin detener el escaneo en curso. Un minijuego sin resolver no inicia escaneo.

**Architecture:**

- `SensorScreen` (componente reutilizable, sirve para las pantallas provisionales y para el modelo definitivo): tipo de sensor, resaltado por emisión, pose de acercamiento (frente a la pantalla), duración del acercamiento (configuración S3-01), estado mostrado en la pantalla y orquestación del minijuego ↔ sensor.
- `ISensorMinigame`: contrato que implementarán los minijuegos concretos (S3-04, S3-06, S3-08). `ProvisionalSensorMinigame` lo implementa con un botón IMGUI «Resolver minijuego (provisional)» para poder probar el flujo completo hoy.
- `CabinCameraLook` (S1-06) gana un modo «pantalla» con fases `Entering → Focused → Exiting`: detecta pantallas con la misma retícula/raycast del hover, se acerca con suavizado, libera el cursor, suspende inspección, giro entre paredes y hover, dibuja el botón inferior «DESCONECTAR» y, al salir, vuelve a la pose de la pared con la mira centrada y bloquea de nuevo el cursor.
- `VehicleSensorController` avanza los escaneos en `Update` (`TickSensors`), de modo que un escaneo sigue corriendo aunque el jugador salga de la pantalla.
- `ProvisionalSensorScreens` crea las 4 pantallas provisionales en la cabina de pruebas (`CabinTestRig`), una por pared según el GDD 16.8.4: Frente 0° → Sensor Frente, Derecha 90° → Sensor Derecho, Atrás 180° → Sensor Trasero, Izquierda 270° → Sensor Izquierdo.
- `SampleScene`: `Rover_Vehicle` recibe `VehicleSensorController` (S3-01) y `SensorEffectsManager` (S3-02) para que las pantallas tengan sensores reales y cada escaneo aplique sus efectos.

**Tech Stack:** Unity 6 (6000.0.83f1), C#, Input System, IMGUI, NUnit (EditMode).

**Spec:** HU S3-03 (Épica M-03), GDD 16.8.4 (Sistema de Cámara, Navegación Perimetral e Interacción), 16.8.3 (Sensores).

---

## Reglas y decisiones

| Regla HU | Implementación |
|---|---|
| 1. Resaltado al posar la mira | El raycast de la retícula (`UpdateHover`) reconoce `SensorScreen` además de `CabinInteractable`; la pantalla emite luz en su marco. Sin línea de visión (colisionador en medio) no hay resaltado. |
| 2. Clic → acercamiento + cursor libre | Clic izquierdo con pantalla resaltada → `EnterScreenFocus`: interpolación suavizada (SmoothStep) hasta 0.8 m frente a la pantalla; cursor del sistema visible y desbloqueado. |
| 3. Sin navegación entre paredes en la pantalla | En modo pantalla no se mueve la retícula, no hay inspección local, ni giro por bordes, ni hover, ni drag; la cámara queda fija en la pantalla. |
| 4. Botón inferior siempre visible | Botón IMGUI «▼ DESCONECTAR» centrado abajo durante el acercamiento y mientras se está en la pantalla. |
| 5. Al salir vuelven navegación y mira | `ExitScreenFocus` regresa suavemente a la pose de la pared activa, centra la mira, reinicia la inspección local y vuelve a bloquear el cursor. |
| 6. El escaneo sigue al salir | Salir nunca cancela el escaneo; `VehicleSensorController.TickSensors` lo sigue avanzando. |
| 7. Minijuego sin resolver no escanea | Al salir, un intento sin resolver se aborta (`ISensorMinigame.Abort`) y el sensor no recibe `NotifyMinigameCompleted`; al volver a entrar empieza un intento nuevo. |

- **Duración del acercamiento (decisión resuelta):** campo `screenFocusDuration` en `SensorConfig` (JSON por sensor, S3-01), valor por defecto **0.4 s**. Los JSON sin el campo usan 0.4 s.
- **Minijuego mientras hay escaneo activo:** al entrar a una pantalla cuyo sensor ya está escaneando solo se muestra la información; el minijuego empieza cuando el sensor vuelve a reposo.
- **Fuera de alcance:** minijuegos concretos (S3-04/06/08), salida automática al terminar el escaneo (mencionada en el GDD, no en la HU), modelo definitivo de cabina y pantallas.

## File Structure

| Path | Acción | Responsabilidad |
|---|---|---|
| `Assets/Scripts/Sensors/ISensorMinigame.cs` | Create | Contrato de los minijuegos. |
| `Assets/Scripts/Sensors/ProvisionalSensorMinigame.cs` | Create | Minijuego provisional con botón IMGUI. |
| `Assets/Scripts/Sensors/SensorScreen.cs` | Create | Pantalla de sensor: resaltado, pose de acercamiento, estado y minijuego ↔ sensor. |
| `Assets/Scripts/Debug/ProvisionalSensorScreens.cs` | Create | Construye las 4 pantallas provisionales. |
| `Assets/Scripts/Debug/CabinTestRig.cs` | Modify | Crea las pantallas junto con la cabina de pruebas. |
| `Assets/Scripts/Camera/CabinCameraLook.cs` | Modify | Modo pantalla, hover de pantallas y botón de salida. |
| `Assets/Scripts/Sensors/VehicleSensorController.cs` | Modify | `TickSensors` en `Update`. |
| `Assets/Scripts/Sensors/SensorConfig.cs` + 4 JSON | Modify | `screenFocusDuration` (0.4 s). |
| `Assets/Scenes/SampleScene.unity` | Modify | `VehicleSensorController` y `SensorEffectsManager` en `Rover_Vehicle`. |
| `Assets/Tests/Editor/SensorScreenAccessTests.cs` | Create | Escenarios 1–5 y reglas. |

## Verificación en Play Mode

1. Play en `SampleScene`. En cada pared hay una pantalla provisional («SENSOR FRENTE», etc.).
2. Mover la retícula sobre la pantalla → se resalta. Clic → la vista se acerca y aparece el cursor del sistema, el panel del minijuego provisional y el botón «▼ DESCONECTAR».
3. Mover el mouse → la cámara no se mueve ni gira de pared.
4. «Resolver minijuego» → la pantalla muestra «Escaneando …». «DESCONECTAR» → la vista vuelve a la pared con la mira al centro; al volver a apuntar, la pantalla sigue mostrando el progreso del escaneo.
5. Entrar, salir sin resolver → la pantalla sigue «En reposo» y se puede volver a intentar.

## Review Focus

1. El modo pantalla no deja estados colgados: drag, hover, giro de pared y bloqueo del cursor se restauran al salir.
2. Salir con un minijuego resuelto no cancela el escaneo; salir sin resolverlo no lo inicia.
3. La pose de regreso coincide con la que calcula la navegación normal (sin saltos al reanudar).
