# S5-17 — La luz fluorescente de los sensores frontal y trasero

**Épica:** M-05 (Atmósfera de audio y ambientación) · **Sprint:** S5 · **Stack:** Audio · **SP:** 1
**Rama:** `feature/S5-17-luz-fluorescente-sensores` (base `main`)

## Qué pide la historia

Los sensores frontal y trasero son la única forma de saber qué hay delante y detrás, y hoy se abren en
silencio. El GDD (Sección 12, «Sensor Frontal / Trasero») les da un efecto de **luz fluorescente** que
debe sonar **al activar y al revisar** cualquiera de los dos, una sola vez por acción, sin solaparse
consigo mismo, por encima del ambiente/cabina/motor y por debajo de los avisos críticos.

## Dónde se engancha (verificado en el código actual)

| Punto | Archivo | Qué pasa hoy |
|---|---|---|
| El jugador hace clic en la pantalla | `CabinCameraLook.Update` → `EnterScreenFocus(screen)` | Acerca la cámara, libera el cursor y llama `screen.BeginFocus()` |
| La pantalla abre el intento | `SensorScreen.BeginFocus()` | Enciende el minijuego del sensor (Frente: botón; Trasero: casillas) |
| El sensor arranca el escaneo | `SensorBase.NotifyMinigameCompleted()` | Emite `ScanEffectsRegistered` (una vez por escaneo) |
| El audio de la cabina | `CabinAudioController` | `Instance` global, `sfxSource` + `sfxGroup`, API `PlaySFX(clip, volume)` |

**Lo engancho en `SensorScreen.BeginFocus()`**, que es exactamente «el jugador activa o revisa la
pantalla del sensor»: se dispara al abrir (activar) y al volver a entrar (revisar). Correr en
`NotifyMinigameCompleted` sería «escaneo completado», que es otra cosa y además no ocurre en el
Sensor Frente cuando el jugador entra y sale sin resolver el minijuego.

Filtro de tipo: solo `SensorType.Frente` y `SensorType.Trasero` (Regla 2 y «Fuera»: el topográfico y
los demás van en sus propias HUs).

## Decisiones

1. **Un solo clip, dos sensores.** `CabinAudioController.PlayFluorescent()` es la única puerta; los dos
   sensores comparten el mismo `AudioClip` y el mismo volumen (Regla 2).
2. **No se solapa consigo mismo.** Si el efecto sigue sonando, una activación nueva **reinicia** el
   one-shot en lugar de superponer otro (Escenario 2). Se hace con una `AudioSource` dedicada, no con
   `PlayOneShot` en la fuente compartida: `PlayOneShot` mezcla voces y no se puede cortar.
3. **Volumen de interfaz, por debajo de los avisos críticos.** Volumen propio `fluorescentVolume`
   (por defecto 0.55) sobre el grupo `sfxGroup`; los avisos críticos (alarma de oxígeno, muerte) van a
   mayor volumen (0.85 / 1.0), así que el zumbido nunca los tapa (Escenario 4, Regla 3).
4. **Un solo punto de disparo.** `SensorScreen.BeginFocus`, no en los minijuegos: así no hay que tocar
   `FrontSensorMinigame` ni `RearSensorMinigame` (Regla 4: esta HU no cambia el funcionamiento de los
   sensores) y el sonido es idéntico en los dos (Escenario 3).
5. **Clip real, sin provisional sintetizado.** El clip del diseño ya está en
   `Assets/Audio/SFX/fluorescent_light.wav`. A diferencia de S4-05/S4-08/S4-03 (que no tenían clip y
   usan placeholders sintetizados), aquí el material existe, así que no se inventa nada.
6. **Instalador re-ejecutable, no YAML a mano.** Igual que `VehiclePowerInstaller` /
   `VehicleOxygenInstaller`: un `S5-17` installer que asigna el clip en `CabinAudioController` y deja la
   escena guardada. Un merge ya dejó una vez un mando fuera de la escena; un instalador re-ejecutable
   lo repara en un comando.

## Entregables

- `Assets/Audio/SFX/fluorescent_light.wav` (+ `.meta`) — clip del diseño.
- `CabinAudioController`: campo `fluorescentClip`, volumen, fuente dedicada y `PlayFluorescent()`.
- `SensorScreen.BeginFocus()`: disparo para Frente/Trasero.
- `SensorScreen.EndFocus()`: apagado con fundido (misma duración que el alejamiento de cámara).
- `CabinAudioController.StopFluorescent(fadeSeconds)` + corrutina de fundido sobre su propia fuente.
- `Assets/Scripts/Editor/FluorescentLightInstaller.cs`: asigna el clip y guarda la escena.
- `Assets/Tests/Editor/FluorescentLightTests.cs`: 4 escenarios + reglas + fundido de salida (12 tests).
- `Assets/Scenes/SampleScene.unity`: `fluorescentClip` cableado por el instalador (3 líneas).

## Comportamiento final: el zumbido dura lo que la pantalla

Decisión del PM: **al entrar suena, al salir se apaga con un fundido**. El zumbido es la lámpara de esa
pantalla, así que se enciende y se apaga con ella, igual que la cámara se acerca y se aleja.

- El fundido usa `screenFocusDuration` del sensor (0.4 s por defecto), la misma duración que la
  transición de cámara: sonido e imagen se apagan juntos.
- Va sobre la fuente del zumbido, **no** sobre el grupo SFX: bajar el grupo bajaría también la alarma de
  oxígeno y el golpe de muerte.
- Volver a entrar durante el fundido lo **cancela** y reinicia el zumbido a volumen pleno: el jugador no
  se queda con un sonido a medio apagar.
- Salir de una pantalla que no tiene este sonido (lateral, panel) no toca el zumbido del frontal.
- Sigue siendo un one-shot (`loop = false`): no se convierte en bucle.

## Verificación

- `FluorescentLightTests`: **12/12 en verde** (EditMode, copia con Library reutilizada).
- Suite EditMode completa: **667/674**. Los 7 fallos son los **preexistentes de `main`**
  (verificado con `git archive` del merge-base + misma suite: 7 fallos idénticos, ninguno nuevo):
  4 de `LeftSensorMinigameTests`, 1 de `RearSensorScreenViewTests` y 2 de movimiento en
  `SampleSceneHierarchyTests` (deriva lateral 0.0009 y reversa en el límite −2.5). Es la misma
  deuda que S4-03 ya documentó.

## Notas de audio (medición y ajuste de nivel)

Medición con ffmpeg `loudnorm` (ITU-R BS.1770 / EBU R128, el mismo algoritmo que usan Sony ASWG-R001,
Wwise y AudioKinetic para juegos):

| Clip | LUFS integrado | True Peak |
|---|---|---|
| `fluorescent_light.wav` (original) | −42.46 | −28.87 |
| `crank_electric_loop.wav` | −20.65 | −9.90 |
| `engine_loop.wav` | −25.50 | −14.73 |
| `cabin_loop.wav` | −44.93 | −34.84 |

El zumbido venía **22 dB por debajo** del otro efecto de interfaz del proyecto: era inaudible por el
clip, no por el fader. Subir el grupo para compensarlo habría subido también la manivela, la alarma de
oxígeno y la muerte.

**Qué se hizo** (criterio ASWG/ITU: cada clip normalizado a un loudness conocido y el fader del grupo
cerca de 0 dB):

1. `fluorescent_light.wav` normalizado a **−20.4 LUFS / −7.1 dBTP** con `loudnorm=I=-20:TP=-1.5`,
   reexportado a PCM 24-bit plano (el `pcm_s24le` de ffmpeg escribe WAVE_FORMAT_EXTENSIBLE, que Unity
   importa pero conviene evitar). Queda a ~1 dB del `crank_electric_loop.wav`.
2. Grupo **SFX** de −3 dB a **0 dB** (una línea del snapshot). Sube +3 dB todos los efectos de interfaz;
   Master sigue en −3 dB, así que sobra headroom y nada satura.

Nivel resultante (aprox., LUFS del clip + 20·log10(volumen) + grupo + master):

```text
fluorescent (antes)   -42.5  -5.2  -3.0  -3.0  =>  -53.7 LUFS   inaudible
crank_electric        -20.6  -3.1  -3.0  -3.0  =>  -29.7 LUFS   referencia
fluorescent (ahora)   -20.4  -5.2   0.0  -3.0  =>  -28.6 LUFS   al nivel de la manivela
```

El zumbido queda ~1 dB por encima de la manivela, dentro del rango normal de un efecto de interfaz y
siempre por debajo de la alarma de oxígeno (volumen 0.85) y la muerte (1.0), como pide la Regla 3.

## Revisión de mezcla completa (todos los sonidos del proyecto)

Medición de los 6 clips con ITU-R BS.1770 / EBU R128 (el estándar de Sony ASWG-R001, Wwise y
AudioKinetic) antes de tocar nada:

| Clip | LUFS | True Peak | Hallazgo |
|---|---|---|---|
| `ambient_1_loop.wav` | −16.38 | −0.99 | **riesgo de saturar** + DC offset 0.0201 |
| `cabin_loop.wav` | −44.93 | −34.84 | **casi inaudible**, 1.6 dB de rango dinámico |
| `engine_loop.wav` | −25.50 | −14.73 | correcto |
| `reverse_loop.wav` | −25.28 | −11.80 | correcto |
| `crank_electric_loop.wav` | −20.65 | −9.90 | correcto, pero **fuera del mixer** |
| `fluorescent_light.wav` | −20.36 | −7.08 | normalizado en esta HU |

### Los tres hallazgos y su arreglo

1. **`ambient_1_loop` a −0.99 dBTP con DC offset.** Era el único clip con riesgo real de saturar. Se
   normalizó a **−23.0 LUFS / −9.11 dBTP** con un `highpass` de 15 Hz que además quitó el DC offset
   (0.0201 → 0.000026). Formato conservado: 2ch / 32-bit / 44100 Hz, mismo tamaño de archivo.
2. **`cabin_loop` a −44.9 LUFS.** Estaba 32 dB por debajo del ambiente, o sea prácticamente ausente.
   Normalizado a **−23.12 LUFS / −13.01 dBTP**. Conservado 2ch / 16-bit / 44100 Hz.
3. **`Crank.prefab` y `SeesawLever.prefab` con `OutputAudioMixerGroup: {fileID: 0}`.** Sus `AudioSource`
   iban directas al AudioListener, así que **el volumen maestro no las afectaba**. Asignado el grupo
   **SFX** en ambos prefabs y en sus builders (`CrankBuilder`, `SeesawLeverBuilder`) para que un rebuild
   no lo pierda. De paso se quitó la referencia muerta a `seesaw_lever_clack.wav` (archivo inexistente):
   el `SeesawLeverController` ya cae a su golpe sintetizado.

### Balance resultante

Con todos los clips normalizados y el grupo SFX en 0 dB:

```text
Efecto                 Clip LUFS   Vol     Grupo   Master  →  Resultante
ambient_1_loop           -23.0     -6.9     -6.0     -3.0      -38.9 LUFS
cabin_loop               -23.1     -5.2     -8.0     -3.0      -39.3 LUFS
engine_loop              -25.5     -4.4     -6.0     -3.0      -38.9 LUFS
reverse_loop             -25.3     -4.4     -6.0     -3.0      -38.7 LUFS
crank_electric_loop      -20.6     -6.0      0.0     -3.0      -29.7 LUFS
fluorescent_light        -20.4     -5.2      0.0     -3.0      -28.6 LUFS
```

Los cuatro loops de fondo quedan juntos en ~−39 LUFS (ambiente, cabina, motor y reversa), y los dos
efectos de interfaz quedan ~10 dB por encima, en ~−29 LUFS. Es decir: **ninguno tapa a otro** porque
ocupan escalones distintos, y los efectos de acción siempre se oyen sobre el fondo. La alarma de oxígeno
(volumen 0.85) y la muerte (1.0) siguen por encima de todo, como pide la Regla 3.

Los sonidos sintetizados (alarma, respiración, muerte, victoria, impacto, destrucción) no son archivos y
no se pueden medir con `loudnorm`; sus amplitudes están entre 0.45 y 0.8 sobre la envolvente, con
`Mathf.Clamp` a ±1, así que no saturan. Se dejan como están: son provisionales y el ajuste fino de esos
es parte de la mezcla final, que la HU deja fuera de alcance.

## Verificación

- `FluorescentLightTests` + `HandCrankTests` + `SeesawLeverTests`: **52/52 en verde**.
- Suite EditMode completa: **667/674**. Los 7 fallos son los **preexistentes de `main`**
  (verificado con `git archive` del merge-base + misma suite: 7 fallos idénticos, ninguno nuevo):
  4 de `LeftSensorMinigameTests`, 1 de `RearSensorScreenViewTests` y 2 de movimiento en
  `SampleSceneHierarchyTests` (deriva lateral 0.0009 y reversa en el límite −2.5). Es la misma
  deuda que S4-03 ya documentó.
- Unity reimportó los WAV sin errores, con los mismos GUID; los prefabs conservan el grupo SFX.

## Fuera de alcance

- Sonido del sensor topográfico, panel de energía/oxígeno e interferencia (sus propias HUs).
- Los cuatro avisos de los minijuegos.
- Funcionamiento e información de los sensores.
- Mezcla final del juego.

## Verificación

- `FluorescentLightTests`: **12/12 en verde** (EditMode, copia con Library reutilizada).
- Suite EditMode completa: **667/674**. Los 7 fallos son los **preexistentes de `main`**
  (verificado con `git archive` del merge-base + misma suite: 7 fallos idénticos, ninguno nuevo):
  4 de `LeftSensorMinigameTests`, 1 de `RearSensorScreenViewTests` y 2 de movimiento en
  `SampleSceneHierarchyTests` (deriva lateral 0.0009 y reversa en el límite −2.5). Es la misma
  deuda que S4-03 ya documentó.
- Unity reimportó el WAV con el mismo GUID (0.1 s de import), y el grupo SFX quedó en 0 dB.