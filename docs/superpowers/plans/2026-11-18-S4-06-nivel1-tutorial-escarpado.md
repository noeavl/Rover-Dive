# S4-06 — Misión 1: tutorial escarpado — Implementation Plan

**Goal:** Primer mapa fijo del juego: terreno escarpado con barrancos, escalones y rocas, sin enemigos, legible con los sensores, cruzable de forma constante en 5–8 minutos y con varias salidas.

**Spec:** HU S4-06 (Épica M-04). GDD: Contenido, Progresión y ritmo, Público y plataforma, Estilo gráfico. Rama `feature/S4-06-nivel1-tutorial-escarpado`, base S4-05 (bloqueante).

## Architecture

- `LevelLayout` (`Assets/Scripts/Levels/LevelLayout.cs`): mapa en celdas cuadradas escrito a mano como texto. `.` es barranco y `0`–`9` es suelo a `-0.5 × n` m; `S` es el inicio. Expone la clasificación de bordes:

  | Borde | Diferencia | Efecto |
  |---|---|---|
  | `Open` | mismo nivel | se cruza |
  | `StepDown` | 0.5 m hacia abajo | transitable |
  | `StepUp` | 0.5 m hacia arriba | el vehículo choca: no sube escalones (S2-02) |
  | `Cliff` | vacío o ≥ 1 m hacia abajo | caída (S4-05) |

  También calcula alcanzabilidad y rutas, que usan las pruebas.
- `Mision1TutorialLayout`: el mapa de la Misión 1. Mide 13 × 33 celdas de 12 m (156 × 396 m) y está en `x = 1000 m`, lejos del suelo de pruebas de SampleScene. Tiene 4 rocas colocadas a mano y 7 marcas de lección.
- `LevelGeometryBuilder`: genera bloques low-poly de suelo, fusionados en rectángulos por nivel para reducir juntas. También crea:
  - las rocas (`TerrainObstacle`);
  - el `Inicio`, mirando al norte;
  - una `LevelGoal` (trigger) por salida;
  - las marcas `LevelLessonMarker`;
  - la `Atmosfera`.
- `Mision1TutorialBuilder` (editor): **Tools/Rover-Dive/Niveles/Generar Misión 1 (Tutorial)** escribe `Assets/Resources/Levels/Mision1_Tutorial.prefab`. Para editar el nivel se cambia el mapa y se regenera.
- `LevelSession`: al dar Play instancia la Misión 1 desde Resources y coloca el vehículo en el inicio. `CabinTestRig` lo llama primero, así que el foco colgante se cuelga ya en el inicio. Con el tutorial activo, `AllowsThreats = false` y no se crean el monstruo ni los Interesados provisionales de S3. **Tools/Rover-Dive/Niveles/Cargar Misión 1 al dar Play** lo desactiva para volver al suelo de pruebas.
- `LevelDefinition.GoalReached`: evento para S4-08 (victoria y desbloqueo de la Misión 2).
- `LevelAtmosphere`: reutiliza `ambient_1_loop` como una presencia lejana en 3D. Crece y se apaga cada 25–55 s, a 45–90 m del vehículo y con volumen máximo de 0.3; nunca se acerca ni coincide con nada real.

## Recorrido (sur → norte)

1. **Inicio (5,1):** el barranco está 6 m detrás, así que el Sensor Trasero tiene lectura desde el primer escaneo.
2. **Roca a ~33 m al frente:** el Sensor Frente marca X en ambas orugas y se rodea por el carril derecho.
3. **Cruce en T (fila 7):** el frente es barranco; hay que girar y leer los laterales para elegir brazo (oeste u este).
4. **Escalones de 0.5 m:** no se dibujan como orilla.
5. **Callejón oeste (fila 12):** está al mismo nivel; se sale en reversa con el Trasero.
6. **Pasillo de unión (fila 15):** tiene al lado una cornisa de 1 m que el sensor dibuja y que mata.
7. **Dos rutas al norte:** la oeste tiene una roca en un pasillo de una celda; la este tiene una segunda cornisa.
8. **Zona final:** tres salidas. Las rutas miden 552 m (centro), 600 m (oeste) y 612 m (este).

## Reglas de diseño verificadas por pruebas

- El mapa solo baja. Toda celda alcanzable conserva una salida (sin trampas), porque el vehículo no puede volver a subir.
- Ningún cruce exige un "paso de fe". Cada borde de barranco junto a una celda alcanzable está a media celda (6 m), dentro de la cobertura lateral (25 m). Los escalones son terreno firme y no se dibujan.
- Hay varias rutas. Si se bloquea la ruta corta en las filas 8–14 o 17–24, sigue habiendo camino.

## Duración (Escenario 6)

Un piloto automático cruza cada ruta con física y los mandos del jugador. Gira en Marcha 1 y avanza en Marcha 2.

La sesión se estima así: tiempo de conducción + un ciclo de escaneo cada 24 m (alcance lateral). Cada ciclo es girar 90° y volver (4 s), escanear con el Izquierdo (4 s) y acercarse y alejarse de la pantalla (0.8 s).

Debe quedar entre 5 y 8 min en las tres salidas. Resultado medido:

| Salida | Ruta | Conducción | Sesión estimada |
|---|---|---|---|
| Centro | 553 m | 178 s | 389 s (6.5 min) |
| Oeste | 601 m | 198 s | 426 s (7.1 min) |
| Este | 613 m | 201 s | 429 s (7.2 min) |

Suite EditMode: 506/508. Las 2 fallas (`SampleSceneHierarchyTests` Scenario1/Scenario6 de movimiento) ya fallan igual en `main`.

## Fuera de alcance

- Nivel 2 y La Roca (S4-07).
- Victoria, reinicio y desbloqueo de misiones (S4-08); este nivel solo emite `GoalReached`.
- Música o sonidos nuevos (M-05).
- Indicaciones en pantalla: el juego no tiene tutoriales intrusivos.

## Pendiente de verificación humana

- **Pasada de testers en Play Mode** cruzando solo con sensores. Las pruebas automáticas cubren la física y la geometría, no la lectura humana de las pantallas.
- **Duración real con jugadores.** El modelo de ritmo es una estimación.
