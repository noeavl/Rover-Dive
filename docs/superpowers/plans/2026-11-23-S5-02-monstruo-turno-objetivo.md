# S5-02 — El monstruo recorre el mapa por turnos y elige su objetivo por Atracción — Implementation Plan

**Goal:** El esqueleto del monstruo del nivel 2. Su peligro no es la velocidad sino la imprevisibilidad: espera entre 7 y 10 segundos, decide si vaga o va a por el objeto que más atrae, se empuja hasta allí atravesando rocas y barrancos sin caerse ni salirse del mapa, y se detiene en un punto intermedio del Área en vez de clavarse en el borde. Sin este esqueleto, las 5 reacciones frente al vehículo (S5-03, S5-04) no tienen sobre qué montarse.

**Spec:** HU S5-02 (Épica M-06). GDD 16.6 (Conductas sistémicas del monstruo), 16.2 (objetos «Activos» y ciclo de «Turno»), 16.1 (archivo «Monstruo_Conductas.cfg») y GDD 1.1 §17.2 (el objeto activo atraviesa obstáculos y no cae del mapa). Rama `feature/S5-02-monstruo-turno-objetivo`, base `main`.

**Tech Stack:** Unity 6 (6000.0.83f1), C#, NUnit (EditMode), generador de prefab por `[MenuItem]`.

## Architecture

La regla de oro: **toda la decisión es código puro y el `Rigidbody` es un adaptador fino.** El proyecto no tiene pruebas PlayMode, así que si la decisión viviera dentro del `MonoBehaviour` ninguno de los siete criterios sería comprobable.

- **`MonsterBrain`** (`Assets/Scripts/Monster/`, estático y puro): la decisión 30/70, la selección jerárquica y la aritmética del desplazamiento. Sin GameObjects, sin Rigidbody, sin tiempo. Todas las tiradas de azar entran como parámetros 0–1 y el orden en que se consumen es parte del contrato documentado.
- **`MonsterTargetSnapshot`**: el planificador trabaja sobre valores (posición, Cantidad de Atracción, radio base y radio vigente), no sobre `AttractionBody`. Así la decisión se prueba sin crear escenas y S5-07 podrá sumar el vehículo y los puntos de atracción naturales a la lista de objetivos sin tocar el planificador.
- **`MonsterTurnPlan`**: lo que se decidió, y sobre todo el **punto de llegada**. El plan se calcula una vez al abrir el turno y no se recalcula: el monstruo no persigue un objetivo en movimiento ni corrige el rumbo (no hay pathfinding, GDD 1.1 §17.2).
- **`MonsterController`**: encadena las tres decisiones con el cuerpo físico en un `Tick(float)` puro respecto al reloj, llamado desde `FixedUpdate`. Dos estados en serie, `Waiting` y `Moving`.
- **`MonsterConfig` + `MonsterConfigLoader`**: DTO `[Serializable]` + `JsonUtility` + `StreamingAssets/Config/Monster/MonstruoConductas.json`, con consts `Default*`, `CreateDefault()`, `Sanitized()` y el parámetro `basePath` para las pruebas. Mismo patrón que `AttractionConfig` y `TerrainRules`.
- **`MonsterBuilder`**: `[MenuItem]` re-ejecutable que genera `Assets/Prefabs/Monstruo.prefab` y otro que lo coloca a demanda en la Misión 2 para calibrar.

**Contrato reutilizado, no reinventado.** `AttractionRegistry.All` (S4-07) ya era «para que el monstruo (S5) los perciba»: de ahí sale la lista de objetos con Atracción, con `CurrentAmount`, `CurrentRadius` y `AttractionBody.Config.areaRadius`. La altura del suelo sale de `TerrainGround.TryGetGroundHeight`, el mismo sondeo que usan el filo del mundo y los sensores.

## Decisiones de producto

| Pregunta | Decisión |
|---|---|
| Qué significan «50 Newtons» | El GDD usa la unidad con libertad: la marcha 2 del vehículo es «50 Newtons por segundo» y `VehicleMovementSettings` ya la convirtió en 5 m/s, dejando `baseForce = 50` como dato de compatibilidad. Aquí los 50 N se conservan y se usan de verdad, pero a través de los dos valores que les dan sentido: la masa, que los convierte en aceleración (`F/m` = 1 m/s²), y la amortiguación, que los convierte en velocidad punta (`F/(m·d)` = 5 m/s, la misma del vehículo en marcha 2). El monstruo no es más rápido que el jugador, es impredecible. |
| Por qué no un `AddForce` literal | Con esos números el empuje tiene una constante de tiempo de 5 s y, al soltarlo, 25 m de deriva. Un monstruo así no puede pararse en el rango intermedio del Área, que es el Escenario 5. Se acelera y se frena con la misma aceleración de 50 N y se apunta a un punto de llegada calculado. |
| Cuánto dura un desplazamiento | Lo que tarde en llegar a su punto. El Escenario 5 pide aterrizar en una banda, y una banda es un punto, no una longitud. Medir distancia acumulada se colgaría contra el borde del mapa. |
| Dónde se mide el rango intermedio | Sobre el radio **base** del Área, no sobre el vigente. Los sensores inflan el Área hasta un +100 % durante segundos: una banda calculada sobre el radio inflado caería fuera del Área real en cuanto expira el efecto. |
| El monstruo en el nivel | Prefab + `[MenuItem]` de calibración. Ni `SampleScene.unity` ni `Mision2_Plano.prefab` se tocan: la integración en el nivel 2 es de S5-07. |
| Reacción y acciones | Fuera. El monstruo **no** implementa `IEnemyReaction` en esta HU (ver abajo). |

## Global Constraints

- El turno es **en serie**: espera → desplazamiento → espera. Un frame largo no puede consumir dos esperas; el sobrante se le regala al desplazamiento.
- La espera siempre entre 7 y 10 s, sorteada de nuevo **después** de cada desplazamiento.
- 30 % vagar / 70 % acción determinada, con la frontera estricta: 0.2999 vaga, 0.30 no.
- Jerarquía por Cantidad de Atracción con factor 0.5 por posición; empate → gana el que se registró primero.
- Sin ningún objeto con Atracción en el mapa, la acción determinada degenera en vagar.
- El monstruo **no emite Atracción** (regla 7): no lleva `AttractionBody` y no se elige a sí mismo.
- Atraviesa paredes, rocas y hoyos; nunca sale del mapa ni cae por un borde. Sin pathfinding.
- Todo lo que cambia el comportamiento vive en el JSON.

## Review Focus

1. **El turno no se reinicia a medio desplazamiento.** Es el Escenario 1 entero. A diferencia de los turnos periódicos de `AttractionBody` y `VehicleOxygenController`, que drenan el sobrante en un `while`, aquí hay un solo `if`: dos esperas en un mismo `Tick` romperían la regla. Tests: `ANewTurnStartsOnlyWhenTheDisplacementEnds`, `AHugeFrameConsumesOnlyOneWaitAndSpillsIntoTheDisplacement`.
2. **La frontera del 30/70 y la precisión de coma flotante.** Multiplicar la tirada por 100 da 69.999999 para `0.7f`, y dejar la división como expresión permite evaluarla en doble precisión, donde `0.7f` sí es menor que 0.7. En los dos casos el monstruo vagaría con el 70 % configurado. El umbral se fija en un `float` local antes de comparar. Test: `TheProportionIsAdjustableAndSurvivesItsExtremes`.
3. **El tope de paso no puede dejarlo pegado al borde del Área.** Si el paso del turno se queda corto, el aterrizaje caería en la franja prohibida entre la banda y el borde. El paso se alarga hasta la banda: el tope es un criterio de ritmo, el rango intermedio es un criterio de aceptación. Test: `TheStepCapNeverLeavesItGluedToTheAreaBorder`.
4. **La banda se mide sobre el radio estable.** Test: `TheBandUsesTheStableRadius_SoASensorExpandingTheAreaDoesNotPushItOutside`.
5. **El rango intermedio es variable, y por eso el monstruo no vibra junto a La Roca.** La fracción se vuelve a sortear cada turno, así que con el Área de 120 m se mueve entre 42 y 78 m del objeto. Test: `TheBandIsVariable_SoTwoTurnsOnTheSameTargetDoNotLandOnTheSamePoint`.
6. **Vagar contra el borde rebota, no se congela.** Recortar el destino dejaría al monstruo parado contra la pared invisible sin desplazarse, incumpliendo el Escenario 6. Test: `AgainstTheEdgeTheWanderBouncesInsteadOfFreezing`.
7. **Sobre un hoyo conserva la altura.** `TryGetGroundHeight` devuelve false y la velocidad vertical es 0. Nunca se usan `Classify` ni `IsFirmGround`: esa es la regla que mata al vehículo y no debe alcanzar al monstruo. Tests: `OverAHoleWithNoGroundTheMonsterKeepsItsHeight`, `WithRealPhysicsItCrossesAHoleWithoutFalling`.
8. **Empates y tirada de 1.0 exacta en la selección.** `Random.value` incluye el 1. El orden es estable por índice y el último elemento es la salida de seguridad. Tests: `TiesKeepTheRegistrationOrderSoTheProbabilityIsStable`, `EachPositionHalvesTheProbabilityOfTheOneBefore`.
9. **El registro de Atracción se limpia en las pruebas.** Es estático y en EditMode no se reinicia solo: una entrada que se quede envenenaría a `AttractionBodyTests` y a `Mision2PlanoTests`. `SetUp` lo barre y `TearDown` da de baja lo suyo.
10. **El monstruo no desplaza al sistema provisional de Reacción.** `SensorEffectsManager.ResolveProvider` prefiere cualquier implementación no provisional de la escena: implementar `IEnemyReaction` aquí cambiaría el comportamiento de los sensores sin que nadie lo pidiera.

## Contexto de partida y decisiones

- **El contrato de Atracción no vino de S5-01, vino de S4-07.** La HU lo da por supuesto y existía: `AttractionBody` + `AttractionRegistry`, con el comentario «para que el monstruo (S5) los perciba». No se añadió nada al sistema de Atracción.
- **El vehículo todavía no es un objeto con Atracción.** Su atención sigue siendo `ProvisionalEnvironmentAttention`, que no se registra. Hoy el único emisor del nivel 2 es La Roca, así que la jerarquía de varios objetos no se aprecia en el juego: la cubren las pruebas de `MonsterBrain` y llegará al nivel con S5-07.
- **Sin collider, a propósito.** Es la forma más limpia de cumplir «atraviesa paredes, rocas y hoyos»: no hay nada que resolver, no empuja al vehículo y no contamina el sondeo del terreno ni el Sensor Frente. Es lo que ya hace `ProvisionalRearMonster`, que destruye el suyo con el mismo comentario. S5-03 añadirá el volumen de interacción que necesiten las reacciones.
- **La Y no se congela con una constraint.** Se escribe por velocidad vertical, como el resto del movimiento. Una constraint de posición peleando con una escritura directa es justo el conflicto que se evita, y sin gravedad nada genera velocidad vertical por su cuenta.
- **Los límites del mapa se resuelven en tiempo de ejecución.** El nivel se instancia al dar Play desde `Resources/Levels`, así que ningún valor guardado en la escena podría conocerlos: `TryResolveMapBounds` los deduce de la geometría del terreno del nivel instalado, y el campo serializado queda como respaldo para la escena sin nivel.
- **Misma puerta de amenazas que `CabinTestRig`.** Un monstruo colocado en la escena existiría también al jugar la Misión 1, donde `hasThreats = false` y la regla es «cero enemigos»: el controlador se desactiva solo si el nivel instalado no admite amenazas.
- **Por qué el prefab se genera por menú.** Un merge ya dejó la manivela fuera de la escena una vez (`87dd52e`).

## File Structure

```
Assets/Scripts/Monster/MonsterConfig.cs                      (nuevo, DTO + MonsterConfigLoader)
Assets/Scripts/Monster/MonsterTurnPlan.cs                    (nuevo, MonsterTargetSnapshot + MonsterTurnPlan)
Assets/Scripts/Monster/MonsterBrain.cs                       (nuevo, las decisiones puras)
Assets/Scripts/Monster/MonsterController.cs                  (nuevo, el MonoBehaviour)
Assets/Scripts/Editor/MonsterBuilder.cs                      (nuevo, prefab y colocación de calibración)
Assets/StreamingAssets/Config/Monster/MonstruoConductas.json (nuevo, valores del GDD 16.6)
Assets/Prefabs/Monstruo.prefab                               (nuevo, generado por el builder)
Assets/Materials/Monster/M_Monstruo.mat                      (nuevo, provisional)
Assets/Materials/Monster/M_Monstruo_Ojos.mat                 (nuevo, provisional)
Assets/Tests/Editor/MonsterBrainTests.cs                     (nuevo)
Assets/Tests/Editor/MonsterControllerTests.cs                (nuevo)
Assets/Tests/Editor/MonsterBuilderTests.cs                   (nuevo)
```

Ningún archivo existente se modifica.

## Verificación

56 pruebas EditMode nuevas, verdes, una por cada criterio de aceptación:

| Criterio | Dónde |
|---|---|
| 1 — ciclo de turnos | `MonsterControllerTests`: espera siempre en 7–10 s, sorteo nuevo por turno, nada arranca a medio camino, seguro contra turnos colgados |
| 2 — decisión 30/70 | `MonsterBrainTests`: fronteras estrictas, extremos de 0 % y 100 %, 3 de cada 10 tiradas |
| 3 — selección jerárquica | `MonsterBrainTests`: fronteras en 4/7 y 6/7 con pesos 1 / .5 / .25, orden por Cantidad y no por registro, empates estables, 0 y 1 objetos, factor configurable |
| 4 — desplazamiento físico | `MonsterControllerTests`: rampa y frenada, nunca sale del mapa, reubicación si lo colocan fuera, y dos pruebas con física simulada de verdad (`SimulationMode.Script` + `Physics.Simulate`) |
| 5 — no quedarse en el borde | `MonsterBrainTests`: desde fuera, con el tope corto, desde encima del objeto, desde el centro exacto, con el Área inflada por un sensor y con un Área pequeña |
| 6 — vagar | `MonsterBrainTests`: sin objetivo, dirección horizontal, distancia en rango, rebote en el borde y degeneración sin emisores |
| 7 — sin recompilar | `MonsterControllerTests`: el JSON entregado trae 7, 10, 30 %, 0.5 y 50 N; un JSON roto o imposible se sanea y vuelve al GDD |

El prefab se verifica en `MonsterBuilderTests`: sin colliders, sin `AttractionBody`, cuerpo no cinemático sin gravedad con la masa y la amortiguación de la configuración, marcador del Sensor Trasero, silueta visible con el origen a los pies y el punto de calibración dentro del mapa y del Área de La Roca.

**En el juego** (lo que las pruebas EditMode no pueden dar):

1. `Tools/Rover-Dive/Generate Monster Prefab` y `Tools/Rover-Dive/Place Monster In Mission 2`.
2. `Tools/Rover-Dive/Niveles` → Misión 2, y Play.
3. Con el monstruo seleccionado en la vista de Escena se ven los gizmos: la línea al punto de llegada (roja si persigue, cian si vaga) y los límites del mapa. Espera, decide, se desplaza y vuelve a esperar.
4. Conducir el vehículo hasta ponerlo entre el monstruo y La Roca: lo atraviesa, igual que atraviesa rocas y barrancos, y no cae en los hoyos.
5. Editar `MonstruoConductas.json`, volver a dar Play sin recompilar y ver el ritmo cambiado.
