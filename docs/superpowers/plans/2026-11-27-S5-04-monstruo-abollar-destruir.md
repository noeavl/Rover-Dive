# S5-04 — El monstruo abolla la cabina y, si insiste, destruye el vehículo — Implementation Plan

**Goal:** Cerrar la cadena de reacciones del monstruo. Las tres primeras (S5-03) son el aviso: rondan, se quedan quietas, siguen al vehículo y no le hacen nada. Estas dos son la factura. La Reacción 4 abolla la cabina por la derecha, sacude el interior y deja una marca que el jugador ve hasta que reinicia el nivel; la Reacción 5, que solo se dispara después de una abolladura, destruye el vehículo y termina el intento. Sin este cierre el monstruo amenaza pero nunca cumple, y el juego no tiene condición de derrota por enemigo.

**Spec:** HU S5-04 (Épica M-06). GDD 16.6 (Reacciones 4 y 5 del monstruo), 16.4 (escala de Reacción 0–200 y los 5 componentes de toda acción), 16.1 (archivo «Monstruo_Acciones.cfg»), W-08 del MoSCoW (el monstruo no entra a la cabina) y P15 / GDD 1.1 §16.9 (tocar al monstruo no mata). Rama `feature/S5-04-monstruo-abollar-destruir`, base `main` (S5-03 ya está fusionado).

**Tech Stack:** Unity 6 (6000.0.83f1), C#, NUnit (EditMode), instalador de escena por `[MenuItem]`.

## Architecture

Se respeta la regla de oro del proyecto: **toda la decisión es código puro y el `MonoBehaviour` es un adaptador fino**, con la calibración en JSON de `StreamingAssets` y cada criterio de aceptación cubierto por una prueba EditMode.

- **`MonsterVehicleReactionBrain`** gana dos niveles (`DentCabin`, `DestroyVehicle`) y un parámetro: `SelectLevel(reacción, cabinaAbollada, config)`. Se sigue evaluando de mayor a menor umbral, ahora con Destruir y Abollar arriba. Más la geometría de «la parte trasera o delantera» (`NearestAxialSign`, `AxialPoint`), hermana de la de «el lado más cercano» que ya existía.
- **`MonsterVehicleReactionController`** añade dos casos a `BeginActive` (colocación) y dos a `TickActive` (el golpe, que cae una sola vez al cruzar su instante). La Reacción 4 **reutiliza el camino de salida compartido** de S5-03, así que la exclusión del turno siguiente y el +20 salen gratis. La Reacción 5 no sale del Área: el intento terminó, y el controlador pasa a una fase terminal (`Finished`) que congela al monstruo.
- **`VehicleCabinDamage`** (en `Rover_Vehicle`) es la **única** superficie que el monstruo toca: `DentFromRight()` y `Crush()`. El monstruo decide cuándo golpea, no cómo se ve ni cómo suena. Detrás hay dos piezas pequeñas en la raíz de la cabina (`PlayerSeat`): `CabinDent` y `CabinShake`.
- **`CabinDent` + `CabinDentMesh`**: la abolladura es una **deformación**, no una calcomanía. Un panel subdividido sobre la cara interior de la pared derecha, con los vértices hundidos hacia el jugador por una campana gaussiana que se agota justo en el borde para que la chapa empalme sin escalón. La geometría vive en funciones puras y se prueba sin escena.
- **`CabinShake`**: sacude la raíz de la cabina, no la cámara.
- **`VehicleDestructionCause` + `VehicleTerrainGuard.Destroy(cause)`**: la destrucción del vehículo deja de ser anónima. `DestroyByFall()` queda como atajo y S4-05 no cambia de comportamiento.
- **`GameFlow`** gana la fase `Defeated` y `ShowGameOver` (inyectable, como `LoadMission` y `ShowCredits`); **`GameOverMenu` + `GameOverMenuHost`** son la pantalla, calcados de `PauseMenu` / `PauseMenuHost` y dibujados con las mismas piezas de `MenuGui`.

**Contrato reutilizado, no reinventado.** La destrucción, el fin del control, el estruendo y el aviso al flujo de niveles ya existían en `VehicleTerrainGuard` (S4-05/S4-08): la Reacción 5 entra por ahí en vez de inventar un segundo camino de derrota. El audio es el Impacto y el Estruendo que ya tiene `CabinAudioController`.

## Decisiones de producto

| Pregunta | Decisión |
|---|---|
| ¿La pantalla de Game Over no era otra HU? | Sus **tres secuencias de muerte** sí. Pero el Escenario 5 pide que la derrota muestre la causa y deje elegir Reintentar o Menu, y hoy `GameFlow` recargaba el nivel solo, sin pantalla: el criterio no sería verificable. Se hace la pantalla mínima —fondo negro, causa, dos entradas— con las piezas que ya usan el arranque (S5-14) y la pausa (S5-15). |
| ¿Y la caída por barranco? | Pasa por la **misma** pantalla, con causa «Caída». Dos caminos de derrota distintos para el mismo hecho (el vehículo quedó destruido) serían una trampa para la HU de las secuencias. Esto cambia la cola de S4-08: el nivel ya no se recarga solo, lo recarga el jugador. |
| ¿Qué se sacude? | `PlayerSeat`, la raíz de la cabina, no la cámara. `CabinCameraLook` es dueño de su `localPosition` y en la Reacción 4 el jugador **sigue conduciendo**, así que no se la puede desactivar como hace la destrucción por caída. Además el GDD pide que se sacuda «el interior de la cabina», y del asiento cuelgan también las paredes, las consolas y los tanques. |
| ¿Por qué la Reacción 4 no elige el lado más cercano? | Porque el GDD dice «la parte derecha», no «el lado más cercano» como en las Reacciones 1 y 2. La abolladura cae siempre en el mismo mamparo; si el monstruo viene por la izquierda, la rodea. |
| ¿Cuánto duran las Reacciones 4 y 5? | El GDD no lo fija: solo describe el golpe. Quedan en el JSON (3 s y 2.5 s, con el impacto a 1 s y 1.2 s) para calibrarlas sin recompilar, como el resto. |
| ¿Cómo se sabe que hubo abolladura previa? | Se lee del **vehículo** (`VehicleCabinDamage.IsDented`), no de una copia en el monstruo. Así reiniciar el nivel —que recarga la escena con una cabina nueva— vuelve a dejar la destrucción fuera de alcance sin ningún código de limpieza. |
| ¿Profundidad del hundimiento? | 0.15 m, moderada a propósito. W-08: el monstruo abolla y sacude, pero «la lata nunca se rompe». La chapa cede hacia el jugador; no se abre un agujero ni se modela nada del otro lado. |
| ¿Audio nuevo? | No. Los sonidos propios del monstruo son de S5-10; aquí se reutilizan el Impacto y el Estruendo que ya existen, para no inventar mezcla ni assets que luego haya que tirar. |

## Fuera de alcance

Reacciones 1 a 3 (S5-03), esqueleto de turnos y contrato (S5-02), daño ambiental por caídas y rocas (S4-05), las tres secuencias de muerte de la pantalla de Game Over, la integración del monstruo en el nivel 2 (S5-07) y los sonidos definitivos del monstruo y la cabina (S5-10).

Como en S5-03, la exclusión de turno de la Reacción 4 todavía no tiene efecto observable en el juego: el vehículo no es un `AttractionBody` hasta S5-07. El mecanismo está probado y listo.

## Verificación

- `MonsterVehicleReactionBrainTests`: tabla de umbrales ampliada (80 → Seguir, 81 sin abolladura → Abollar, 81 con abolladura → Destruir, hasta 200), la abolladura previa no adelanta el umbral ni un punto, duraciones y el +20, y la geometría del eje frente/detrás.
- `MonsterVehicleReactionControllerTests`: los siete escenarios de punta a punta sobre el mismo `Rigidbody` —colocación a la derecha incluso viniendo por la izquierda, abolladura + sacudida, +20, exclusión del turno siguiente, destrucción solo con abolladura previa, colocación delante o detrás, el monstruo que deja de actuar tras destruir, y la marca que sigue ahí cuando se va.
- `CabinDentTests`: el hundimiento en el centro y el borde a ras, la caída desde el centro, la marca en la pared derecha mirando al jugador, `Apply()` idempotente, y que funcione aunque la cabina todavía no esté armada.
- `CabinShakeTests`: la cabina se mueve, la amplitud decae y la pose de reposo vuelve exacta (una sacudida con deriva movería la cabina para siempre).
- `VehicleCabinDamageTests`: abolladura + sacudida en el mismo golpe, destrucción con causa «Aplastamiento», la caída conserva la suya, y la primera causa es la que queda.
- `GameOverMenuTests`, `GameFlowTests`: la derrota va `Playing → CrashPerceiving → Defeated` con la causa, se anuncia una sola vez, y Reintentar recarga la misma misión.
- `MonsterReactionConfigTests`: el JSON publicado trae los valores del GDD y el golpe nunca cae después de que la reacción termine.
- `MonsterBuilderTests`: el monstruo sigue sin colliders (regla 7: tocarlo no mata).
- `SampleSceneHierarchyTests`: los tres componentes siguen instalados en la escena.

Suite EditMode completa en la rama contra el baseline de `origin/main` limpio, para distinguir regresiones del ruido heredado.

## Verificación manual (Editor)

1. `Tools/Rover-Dive/Install Cabin Damage (dent + shake) in SampleScene`.
2. `Tools/Rover-Dive/Niveles` → Misión 2, `Tools/Rover-Dive/Place Monster In Mission 2`, Play.
3. Subir la Reacción del monstruo por encima de 80 usando los sensores cerca de él: debe colocarse a la derecha, sonar el impacto, sacudirse el interior y quedar la marca en el mamparo.
4. Mirar la pared derecha después de que se vaya: la abolladura sigue ahí.
5. Dejar que vuelva con Reacción > 80: se coloca delante o detrás, destruye el vehículo y aparece la pantalla de Game Over con «Aplastamiento».
6. Reintentar → vuelve al inicio del nivel, sin abolladura. Menu → menú de arranque.
7. Conducir contra el monstruo: lo atraviesa y no pasa nada (regla 7).
