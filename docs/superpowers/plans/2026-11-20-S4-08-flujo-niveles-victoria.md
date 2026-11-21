# S4-08 — Flujo de niveles, victoria y reinicio — Implementation Plan

**Goal:** Misión 1 → Misión 2 → final, en orden fijo. La meta completa el nivel con una señal interna y un fundido. Caer por un barranco reinicia el mismo nivel con todo en su estado inicial.

**Spec:** HU S4-08 (Épica M-04). GDD: Reto y recompensa, Progresión y ritmo, Contenido, Mecánicas y sistemas. Rama `feature/S4-08-flujo-niveles-victoria`, creada desde `origin/main` con un merge local de `feature/S4-07-nivel2-plano-con-roca` (S4-07 aún no está en `main`). El conflicto de `DirectionLeverConsole.prefab` se resolvió con la versión de `main`.

## Architecture

- **`GameFlow`** (`Assets/Scripts/Levels/GameFlow.cs`): objeto persistente (`DontDestroyOnLoad`) que se crea solo cuando `LevelSession` instala el primer nivel. Es una máquina de estados que avanza con tiempo real:

  | Fase | Qué pasa | Duración |
  |---|---|---|
  | `Playing` | el jugador conduce | — |
  | `Celebrating` | meta cruzada: fin del control, marcha N (el motor se apaga con su fundido) y sonido de nivel superado | 2.5 s |
  | `CrashPerceiving` | caída: se dejan terminar la sacudida (0.8 s) y el estruendo (1.6 s) de S4-05 | 2.5 s |
  | `FadingOut` | fundido a negro y del audio | 1.5 s |
  | `Loading` | se recarga la escena con la misión que toca | — |
  | `FadingIn` | regreso desde el negro en el inicio del nivel | 1.2 s |
  | `Finished` | tras la Misión 2: negro sin título, sin pantalla de cierre y sin créditos (decisión de PM) | 3 s y el build se cierra |

  `NextMission`: 1 → 2 → 0 (final). Llegar por cualquier salida cuenta igual: todas disparan el mismo `GoalReached`.
- **Reinicio y paso de misión = recargar la escena** (`SceneManager.LoadScene` de la escena activa con `LevelSession.MissionToInstall`). Vehículo, cámara, palancas, foco colgante, energía, apagado (S4-02), manivela (S4-01), sensores y peligros vuelven a su estado inicial sin restaurar nada a mano. El oxígeno (S4-03) quedará cubierto igual. Solo sobreviven `GameFlow` (misión en curso y fundido) y la configuración.
- **`LevelSession`:** instala el nivel en **cada** carga de escena, no solo en la primera, y lleva la cuenta por escena (`scene.handle`). Emite `Installed`, que conecta `GameFlow` con la meta y con `VehicleTerrainGuard.Destroyed`.
- **`CabinTestRig`:** también reconstruye la cabina de pruebas (pantallas de sensores, foco, interactuables) en cada carga, una vez por escena.
- **`ScreenFader`:** canvas de pantalla completa con un único fondo negro. No tiene textos.
- **`CabinAudioController.PlayVictory()`:** usa `victoryClip`. Si no está asignado, suena el provisional de `FlowAudioPlaceholders`: siseo de presión y dos tonos graves ascendentes, un sonido interno sin nada del exterior.

## Verificación

- `GameFlowTests` (11):
  - orden fijo;
  - meta = completado inmediato con la señal interna, una sola vez y desde cualquier salida;
  - Misión 1 → fundido → carga la Misión 2 → empieza en su inicio y vuelve del negro;
  - Misión 2 → final en negro sin textos → cierre;
  - caída → percepción del accidente → recarga del **mismo** nivel;
  - no hay victoria durante una caída ni caída durante una victoria;
  - cada carga de escena reinstala la misión con el vehículo en el inicio;
  - medición de la partida completa.
- Suite EditMode completa: 616/623. Las 7 fallas son las mismas que da `origin/main` limpio: 5 de sensores que dependen del orden y 2 de movimiento S2-02.

## Escenario 6 — duración

Con el piloto automático y el modelo de ritmo de S4-06/S4-07, una partida sin accidentes mide unos **12.9 min**: Misión 1 6.5 min y Misión 2 6.3 min por sus rutas más rápidas, más 5 s de transición en cada una. Es menos que los **~20 min** del GDD.

Ambos niveles cumplen el 5–8 min que piden sus HU, así que el máximo con ese criterio sería ~16 min. Llegar a ~20 min requiere alargar los mapas (alcance de S4-06/S4-07) o aceptar que el jugador real, que explora, cae y reinicia, tarde más que el piloto. **Queda para decisión de PM.**

## Fuera de alcance

- Muerte por el monstruo (S5): basta con emitir el mismo reinicio.
- Menú principal, estadísticas y logros.
