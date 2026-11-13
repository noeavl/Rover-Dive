# S3-06 — Operar el minijuego y la línea del terreno del Sensor Izquierdo — Implementation Plan

**Goal:** En la pantalla del Sensor Izquierdo, el jugador une los 3 puntos señalados (verdes) de una cuadrícula de 9 en cualquier orden; al lograrlo el sensor inicia su efecto de inmediato y la pantalla muestra, como un mapa topográfico de una sola cota, la línea que delimita el borde del terreno firme en los laterales y la parte trasera corta. Pasar por un punto no señalado o soltar a medias genera un patrón nuevo. La parte delantera no se detecta.

**Architecture:**

- `PatternLock` (lógica pura): cuadrícula 3×3, 3 objetivos aleatorios resolubles con trazos rectos, trazo en cualquier orden, fallo al pasar por un punto no señalado o al soltar a medias, éxito al conectar el tercer objetivo.
- `LeftSensorMinigame : ISensorMinigame` (pantalla del Izquierdo): convierte el mouse (cursor libre del modo pantalla de S3-03) a coordenadas de la cuadrícula, barre el segmento entre posiciones del puntero para no saltarse puntos, regenera el patrón al fallar (siempre distinto al anterior) y al resolver avisa a la pantalla → `LeftSensor.NotifyMinigameCompleted()`.
- `LateralTerrainScanner` (en `Rover_Vehicle`): cobertura elíptica — laterales a distancia media (25 m), trasera corta (8 m) y recorte en «V» de ±45° al frente (GDD 16.8.3, zona morada). Por cada dirección (cada 5°) sondea el suelo hacia abajo desde fuera de la carrocería hacia afuera; el primer punto sin suelo o con un desnivel mayor a 0.75 m bajo la base del vehículo es el borde (refinado por bisección). Devuelve `TerrainEdgeScan` con los radios de cobertura, las distancias al borde y los segmentos del contorno.
- `LeftSensorScreenView`: dibuja la cuadrícula (objetivos en verde, trazo conectado) mientras hay intento, y durante el escaneo el mapa: vehículo, contorno de la cobertura y **una sola línea** de terreno firme, con la leyenda «BORDE DE TERRENO FIRME» o «SIN BORDE EN LA COBERTURA».
- Pantalla provisional del Izquierdo (`ProvisionalSensorScreens`): usa el minijuego real en lugar del provisional de S3-03.

**Spec:** HU S3-06 (Épica M-03), GDD 16.8.3 — Sensor Izquierdo.

---

## Reglas y decisiones

| Regla / escenario | Implementación |
|---|---|
| E1 / R1 — 3 de 9 puntos en cualquier orden → efecto inmediato | `PatternLock` acepta cualquier orden; al conectar el tercero el minijuego se resuelve en ese mismo frame y el sensor inicia el escaneo. |
| E2 / R2 — punto no señalado o a medias → patrón nuevo | Fallo inmediato al pasar por un punto no señalado; al soltar sin terminar también. Se genera otro patrón aleatorio distinto al anterior. |
| E3 / R4 — una sola línea del borde del terreno firme | Al iniciar el escaneo se sondea la cobertura y se dibuja una única cota (línea de contorno) en el mapa de la pantalla. |
| E4 / R3 — sin cobertura al frente | Recorte en V de ±45°: ninguna dirección frontal se sondea. |

- **Terreno firme:** hay suelo bajo el punto y no está más de 0.75 m por debajo de la base del vehículo. Obstáculos sobre el suelo no son barrancos.
- **Cuándo se dibuja:** la línea se calcula al iniciar cada escaneo y se muestra mientras el escaneo está activo (4 s, S3-01). Las 3 actualizaciones dentro del escaneo son de S3-07; la vista ya recalcula por id de escaneo para extenderlo fácil.
- **Escena de pruebas:** no hay barranco en `SampleScene` (el suelo de 300×300 m lo mantiene el sincronizador de escena). La detección se verifica con barrancos construidos en las pruebas EditMode; en Play la pantalla mostrará «SIN BORDE EN LA COBERTURA» hasta que exista un desnivel cerca.
- **Fuera de alcance (S3-07):** actualizaciones durante el escaneo, duración y efectos sobre el entorno.

## File Structure

| Path | Acción |
|---|---|
| `Assets/Scripts/Sensors/PatternLock.cs` | Create |
| `Assets/Scripts/Sensors/LeftSensorMinigame.cs` | Create |
| `Assets/Scripts/Sensors/LateralTerrainScanner.cs` | Create |
| `Assets/Scripts/Sensors/LeftSensorScreenView.cs` | Create |
| `Assets/Scripts/Debug/ProvisionalSensorScreens.cs` | Modify — panel del Izquierdo |
| `Assets/Scenes/SampleScene.unity` | Modify — `LateralTerrainScanner` en `Rover_Vehicle` |
| `Assets/Tests/Editor/LeftSensorMinigameTests.cs` | Create |
| `Assets/Tests/Editor/FrontSensorMinigameTests.cs` | Modify — el Izquierdo ya no usa el minijuego provisional |

## Verificación en Play Mode

1. Play, girar a la pared izquierda y hacer clic en la pantalla «SENSOR IZQUIERDO»: aparece la cuadrícula con 3 puntos verdes.
2. Mantener el clic sobre un punto verde y arrastrar por los otros dos (en cualquier orden): al llegar al tercero empieza el escaneo y aparece el mapa.
3. Pasar por un punto gris o soltar a medias: aparece otro patrón.
4. En la escena actual el mapa indica «SIN BORDE EN LA COBERTURA» (no hay barrancos cerca).
