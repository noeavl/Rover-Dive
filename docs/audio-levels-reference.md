# Referencia de niveles de audio (rover-dive)

Guía de niveles para que todos los sonidos del proyecto convivan sin taparse. Es la referencia que se
usó para la revisión de mezcla de S5-17; cuando se añada un clip nuevo, se mide y se ubica aquí antes de
meterlo al mixer.

## El estándar

**Sony ASWG-R001** — *Average Loudness and Peak Levels of Audio Content on Sony Interactive
Entertainment Platforms* (v1.2, marzo 2024). Es la recomendación que sigue PlayStation Studios y la que
citan Wwise/AudioKinetic para mezclar juegos.

| Concepto | Valor | Nota |
|---|---|---|
| Loudness de programa (consola) | **−24 LUFS** ±2 | El objetivo global del juego |
| Loudness de programa (portátil/móvil) | **−18 LUFS** ±2 | |
| Pico máximo (true peak) | **−1 dBTP** | Nunca 0 dBFS: el ASWG lo llama "mala práctica de ingeniería" |

Fuente: <https://github.com/Sony-ASWG/Loudness> · Wwise: *Mastering a Game with Wwise, Part 1*
(<https://www.audiokinetic.com/en/blog/mastering-a-game-with-wwise-part1/>)

### Terminología

- **LUFS / LKFS** — son la misma unidad. Loudness K-weighted relativo a escala completa. Es la medida
  perceptual del volumen (más negativo = más bajo).
- **dBTP** — true peak relativo a escala completa. El pico real de la señal, que puede estar *entre*
  muestras (por eso el pico de muestra no basta).
- **dBFS** — dB relativos a escala completa, medida de amplitud de muestra. No equivale a dBTP.

## Cómo se mide

Con ffmpeg y el filtro `loudnorm`, que implementa ITU-R BS.1770 / EBU R128:

```bash
ffmpeg -hide_banner -nostats -i clip.wav \
  -af loudnorm=I=-24:TP=-1:print_format=json -f null - 2>&1 \
  | grep -E '"input_i"|"input_tp"'
```

`input_i` es el LUFS integrado y `input_tp` el true peak.

## Si hay que tocar un clip

Un clip **se puede recortar, limpiar y nivelar siempre que haga falta**: lo que no se regraba es el
contenido. Si el sonido del diseño trae silencio de entrada, cola de sala, estéreo que el juego no usa o
un nivel que no encaja, se edita el WAV. Lo que se arregla editando el clip **no** se arregla subiendo el
fader del grupo (regla 1 de más abajo).

Los clips de otras HUs no se tocan: uno mal nivelado es un hallazgo para el PM, no una edición silenciosa.

### Herramientas

| Herramienta | Para qué |
|---|---|
| `afinfo` (macOS) | formato real del archivo: canales, frecuencia, bits y duración. Es lo primero que se corre: un WAV puede llegar a 96 kHz estéreo 24-bit sin avisar. |
| `ffmpeg` (y `ffprobe`) | recortar (`atrim`), pasar a mono y 44.1 kHz, quitar DC (`highpass=f=15`), fundidos (`afade`), normalizar (`loudnorm`, `volume`) y medir (`astats`). |
| `python3` + `wave` + `numpy` | envolvente para decidir dónde cortar, cerrar lazos con crossfade circular y comprobar DC y saltos de empalme. |
| Instalador de editor (`Tools > Rover-Dive > Audio`) | dejar el `.wav` como PCM mono 44.1 kHz en Unity y asignarlo en la escena. Nunca a mano en el inspector ni en el YAML. |

`ffmpeg` se instala con `brew install ffmpeg`; `afinfo` viene con macOS y `numpy` con el `python3` del
sistema en este equipo.

### La receta

1. **Medir el formato.** Sin esto no se sabe qué se está recortando.

```bash
afinfo clip.wav | grep -E "Data format|estimated duration"
```

2. **Medir loudness, pico y DC.**

```bash
ffmpeg -hide_banner -nostats -i clip.wav -af loudnorm=I=-24:TP=-1.5:print_format=json -f null - 2>&1 \
  | grep -E 'input_i|input_tp'
ffmpeg -hide_banner -nostats -i clip.wav -af astats=measure_overall=DC_offset:measure_perchannel=none \
  -f null - 2>&1 | grep "DC offset"
```

3. **Decidir el corte con la envolvente, no a ojo.** RMS en ventanas de 20–50 ms: dónde nace el ataque,
   dónde muere la cola.

```bash
python3 - clip.wav <<'PY'
import sys, wave, numpy as np
w = wave.open(sys.argv[1]); sr, ch, n = w.getframerate(), w.getnchannels(), w.getnframes()
d = np.frombuffer(w.readframes(n), dtype=np.int16).astype(float) / 32768.0
d = d.reshape(-1, ch).mean(axis=1); w.close()
win = int(0.05 * sr); k = len(d) // win
db = 20 * np.log10(np.maximum(np.sqrt(np.mean(d[:k*win].reshape(k, win) ** 2, axis=1)), 1e-9))
for i in range(min(k, 40)):
    print("t=%5.2fs %6.1f dBFS %s" % (i * 0.05, db[i], "#" * int(max(0, (db[i] + 80) / 2))))
PY
```

   Criterio: el ataque queda a **0 s** con 30–50 ms de pre-roll (evita que suene a corte), y el final
   donde la cola cae bajo **−40 dBFS** o se acumula el 99 % de la energía. Un clip que se repite cada
   0.5 s no puede durar 11 s.

   > El bloque asume **PCM 16-bit** (lo que se entrega al proyecto). Un WAV de 24-bit —como llegan los
   > del diseño— se decodifica a mano desde `np.uint8` en grupos de 3 bytes, o se convierte antes con
   > `ffmpeg -i clip.wav -c:a pcm_s16le tmp.wav`.

4. **Recortar, pasar a mono 44.1 kHz y quitar el DC.** Fundido de entrada de 3 ms y de salida de
   0.15–0.25 s; sin el de salida, cortar en mitad de la señal deja un clic.

```bash
ffmpeg -y -i entrada.wav \
  -af "atrim=start=1.45:end=4.20,asetpts=N/SR/TB,highpass=f=15,afade=t=in:st=0:d=0.003,afade=t=out:st=2.55:d=0.20" \
  -ar 44100 -ac 1 -c:a pcm_s16le Assets/Audio/SFX/salida.wav
```

5. **Nivelar al objetivo de la banda** (−24 a −25 LUFS para efectos, techo −1.5 dBTP):

   - **Clips cortos** (golpes, avisos, menos de 3 s): ganancia lineal con
     `volume=<I objetivo − I medido>dB`. `loudnorm` necesita varios bloques de 400 ms y con 2 s de golpe
     su medición no es estable; la ganancia sí desplaza el LUFS exacto y no toca el carácter.
   - **Loops largos** (música de 19 s o más): `loudnorm` en dos pasadas con `measured_I`, `measured_TP`,
     `measured_LRA`, `measured_thresh` y `offset` de la primera (ver la nota de la música de aviso
     crítico). Si el empalme no cierra, se cierra con un crossfade circular de 60 ms en `numpy` y se
     verifica que `|primer sample − último sample| < 0.05`.

6. **Verificar y registrar.** Volver a medir con `loudnorm` y `astats`, comprobar duración y pico, añadir
   la fila a la tabla de los WAV con su resultante en la mezcla y correr las pruebas de audio de la HU.

7. **Importar en Unity con el instalador de la HU**: PCM, `DecompressOnLoad`, 44.1 kHz, `preloadAudioData`
   y `forceToMono` según el clip. Es idempotente y deja la escena apuntando al clip; el `.meta` resultante
   se commitea junto con el `.wav`.

### Ejemplo real: los clips de impacto del terreno

Los dos llegaron sin ser golpes de un solo uso —`impact_1_effect.wav` mono 44.1 kHz 24-bit de 11.02 s con
el ataque en 1.50 s, y `impact_2_effect.wav` estéreo 96 kHz 24-bit de 4.00 s— y salieron así:

| Clip | Entrada | Salida |
|---|---|---|
| `impact_1_effect.wav` | 11.02 s, ataque en 1.50 s, ~6 s de cola bajo −50 dBFS | `atrim 1.45→4.20`, **2.750 s**, mono 44.1 kHz, −25.00 LUFS, −6.19 dBTP, DC −0.000011 |
| `impact_2_effect.wav` | 4.00 s, estéreo 96 kHz, 1.8 s de retumbe final | `atrim 0→2.22` y a mono, **2.220 s**, −25.01 LUFS, −5.88 dBTP, DC 0.000001 |

Ganancia aplicada: −5.76 dB y −1.21 dB (la diferencia entre el LUFS medido tras el recorte y el objetivo
de −25.0). El detalle de la mezcla está en la nota «Impacto del terreno (S6-06)».

## Los WAV del proyecto

Medidos con `loudnorm`. "Resultante" = LUFS del clip + 20·log10(volumen del Inspector) + grupo + master.

| Clip | LUFS | True Peak | Volumen Inspector | Grupo | Resultante |
|---|---|---|---|---|---|
| `Assets/Audio/Ambient/ambient_1_loop.wav` | −23.0 | −9.11 | 0.42 | Ambient | −39.5 LUFS |
| `Assets/Audio/Ambient/ambient_loop_2.wav` | −23.1 | −2.86 | 0.42 | Ambient | −39.6 LUFS |
| `Assets/Audio/Cabin/cabin_loop.wav` | −23.1 | −13.01 | 0.55 | Cabin | −39.3 LUFS |
| `Assets/Audio/Engine/engine_loop.wav` | −25.5 | −14.73 | 0.60 | Engine | −38.9 LUFS |
| `Assets/Audio/Engine/reverse_loop.wav` | −25.3 | −11.80 | 0.60 | Engine | −38.7 LUFS |
| `Assets/Audio/SFX/crank_electric_loop.wav` | −20.6 | −9.90 | 0.50 | SFX | −29.7 LUFS |
| `Assets/Audio/SFX/fluorescent_light.wav` | −20.4 | −7.08 | 0.55 | SFX | −28.6 LUFS |
| `Assets/Audio/SFX/metal_impact_effect.wav` | −24.0 | −3.37 | 0.95 | SFX | −27.5 |
| `Assets/Audio/SFX/suffocating_effect.wav` | −23.8 | −2.98 | 0.65 | SFX | −30.5 (cama de cercanía S5-19) |
| `Assets/Audio/SFX/breathing_effect.wav` | −23.0 | −5.4 | 0.70 | SFX | −29.1 LUFS |
| `Assets/Audio/SFX/alarm_effect.wav` | −21.0 | −11.0 | 0.85 | SFX | −25.4 LUFS |
| `Assets/Audio/SFX/impact_1_effect.wav` | −25.0 | −6.19 | 0.80 | SFX | −29.9 LUFS |
| `Assets/Audio/SFX/impact_2_effect.wav` | −25.0 | −5.88 | 0.80 | SFX | −29.9 LUFS |
| `Assets/Audio/SFX/chain_rattle_1_effect.wav` | −26.0 | −11.46 | 0.65–0.75 | SFX | −32.7 a −31.5 LUFS |
| `Assets/Audio/SFX/chain_rattle_2_effect.wav` | −26.0 | −9.59 | 0.65–0.75 | SFX | −32.7 a −31.5 LUFS |
| `Assets/Audio/SFX/chair_squeak_1_effect.wav` | −26.0 | −4.34 | 0.45 | SFX | −35.9 LUFS |
| `Assets/Audio/SFX/chair_squeak_2_effect.wav` | −26.0 | −4.61 | 0.45 | SFX | −35.9 LUFS |
| `Assets/Audio/SFX/chair_squeak_3_effect.wav` | −26.0 | −4.65 | 0.45 | SFX | −35.9 LUFS |
| `Assets/Resources/Music/menu_soundtrack.wav` | −19.7 | −1.62 | 0.30 | Master | −33.2 LUFS |
| `Assets/Resources/Audio/Manual/page_turn_1.wav` | −26.0 | −8.57 | 0.70 | SFX | −29.1 LUFS |
| `Assets/Resources/Audio/Manual/page_turn_2.wav` | −26.0 | −9.66 | 0.70 | SFX | −29.1 LUFS |
| `Assets/Resources/Audio/Manual/page_turn_3.wav` | −26.0 | −9.14 | 0.70 | SFX | −29.1 LUFS |
| `Assets/Audio/Music/warning_3_loop.wav` | −24.0 | −6.5 | 0.65 | SFX | −30.7 LUFS |

### Cómo leer esta tabla

- **Loops de fondo** (ambient, cabina, motor, reversa) alrededor de **−39 LUFS** en la mezcla.
- **Efectos de interfaz** (crank, zumbido) alrededor de **−29 LUFS**: unos 10 dB por encima del fondo,
  para que la acción siempre se oiga sin tapar el ambiente.
- **Avisos críticos** (la alarma de oxígeno) van por encima de todo: volumen 0.85 en la fuente, con su
  propio punto en la cadena. La muerte es silenciosa desde que se retiró el golpe pregrabado.
- **La música de menú** (S6-01) es la cama más baja del juego a propósito: **−33 LUFS**, sin ningún otro
  sonido compitiendo en la pantalla de arranque. Un efecto de interfaz a 0.70 (≈ −29 LUFS) queda unos
  6 dB por encima, así que elegir, confirmar o borrar siempre se oye sobre la música.

Ningún sonido satura: el clip más caliente queda en −7.08 dBTP y el techo del proyecto es −1 dBTP. La
música del menú entra a −1.62 dBTP, dentro del techo.

### La música del menú (S6-01)

`Assets/Resources/Music/menu_soundtrack.wav` — clip del diseño (GDD § 12, «Menu Soundtrack»), estéreo
PCM 44.1 kHz, 2:04.5, **−19.72 LUFS / −1.62 dBTP**. Vive en `Resources` porque la pantalla de arranque se
crea en runtime y no puede recibir el clip por serialización.

- **Loop sin costura:** el clip termina en silencio (últimos 100 ms a −38 dB RMS) y el salto entre el
  último y el primer sample es ~−32 dBFS, inaudible. Por eso se importa en **PCM** y no en Vorbis: el
  codificador de Vorbis mete un hueco de decenas de milisegundos en cada vuelta.
- **Corte al entrar:** se corta en seco antes de descongelar el `AudioListener`, para no mezclarse con el
  ambiente del nivel (Regla 2 de la HU).
- **Congelado:** va con `ignoreListenerPause = true`; el menú pausa el `AudioListener` y sin eso la
  música quedaría muda.
- **Primera entrada:** el menú abre en `BeforeSceneLoad`, cuando la escena —y su `AudioListener`— todavía
  no existen. Una voz que arranca en ese instante queda «sonando» sin nadie que la renderice; por eso el
  arranque no se da por cumplido hasta que hay un oyente y la voz se reinicia una sola vez cuando aparece.
  Antes de este ajuste el tema solo se oía al volver al menú desde la partida.

## Música del monstruo (S6-02)

Decisión de producto: **la música del aviso por oxígeno crítico no se usa y no suena.** Con el recurso
bajo sonaba artificial y tapaba la respiración del jugador, así que se retiró del componente; el aviso
puntual (la alarma) sigue intacto. El campo `oxygenWarningClip` ya no existe y el clip
`warning_1_loop.wav` queda sin uso en `Assets/Audio/Music/` (no se borra el archivo del diseño por si se
reaprovecha; no está referenciado por nada).

Queda un solo clip (GDD § 12, «Warning Music»), estéreo PCM 44.1 kHz, normalizado a −24.0 LUFS:
`warning_3_loop.wav` (19.14 s, −6.5 dBTP) para el monstruo muy cerca. El GDD lista tres avisos, pero
«Warning 2» y «Warning 3» comparten enlace.

- **Empalme:** `warning_3` cortaba en mitad del contenido con un salto de 0.0346 (el mayor del archivo),
  así que se cerró con un crossfade circular de 60 ms y el salto pasó a ser un paso normal de muestra.
- **DC:** el MP3 del diseño traía −0.037 y el WAV +0.019; un `highpass=f=15` los dejó en 0.000012.
- **Balance:** `warningVolume = 0.65` (ambiente 0.45 < motor 0.60 < **0.65** < efectos 0.70 < alarma 0.85)
  → −30.7 LUFS: 8.2 dB sobre el ambiente calmado (−38.9), 3.2 dB sobre el ambiente tenso (−33.9),
  1.6 dB bajo la respiración crítica (−29.1) y 5.3 dB bajo la alarma (−25.4).
- **Calibración en el Inspector de `CriticalWarningMusic`:** `fadeInSeconds 0.8`, `fadeOutSeconds 1.2`,
  `monsterCloseTension 0.60` y `monsterReleaseTension 0.50` (histéresis sobre la tensión del ambiente,
  ≈ 3.2 m con el radio de cercanía de 8 m).

## Grupos del mixer

`Assets/Scripts/Audio/Resources/RoverAudioMixer.mixer`

Es la misma mesa de siempre, movida a `Resources` para que una fuente creada en runtime (la música del
menú) pueda engancharse al master. El GUID no cambió: las referencias de `SampleScene` siguen válidas.

| Grupo | fileID | Ganancia | Qué va ahí |
|---|---|---|---|
| Master | `25790ef1c4f484a3fa61d50a8241a676` | −3 dB | Todo |
| SFX | `3aece1753e53b478498de73f0b3a0e1f` | 0 dB | Interfaz, avisos, efectos |
| Ambient | `9c74d111b75bb4ce69139a8e3c1e3261` | −6 dB | Ambiente exterior |
| Cabin | `e30905efcda5445e1b91095a158a57a4` | −8 dB | Cabina |
| Engine | `d874d1639db0a4caf8df90eb09154fb7` | −6 dB | Motor y reversa |

### Reglas de uso

1. **El fader del grupo no es la herramienta para subir un sonido suelto.** Si un clip no se oye, el
   problema casi siempre está en el WAV (nivel de origen), no en el fader: subir el grupo levanta
   también todo lo demás. Se normaliza el clip y el grupo se deja cerca de 0 dB.
2. **Todo `AudioSource` debe llevar grupo.** Una fuente con `OutputAudioMixerGroup: {fileID: 0}` va
   directa al AudioListener y el volumen maestro no la toca. Revisar los prefabs además de los
   controladores: `Crank.prefab` y `SeesawLever.prefab` estuvieron así hasta S5-17.
3. **Los builders deben reasignar el grupo.** Si el componente se crea por código
   (`CrankBuilder`, `SeesawLeverBuilder`, `FluorescentLightInstaller`), el grupo va en el builder, o un
   rebuild lo deja fuera del mixer.

## Errores ya corregidos (S5-17)

Sirven de aviso para no repetirlos:

- **`ambient_1_loop` a −0.99 dBTP con DC offset 0.0201.** Iba a saturar y el offset le robaba
  headroom. Normalizado a −23 LUFS con `highpass` de 15 Hz, que quitó el DC (0.0201 → 0.000026).
- **`cabin_loop` a −44.9 LUFS.** 32 dB por debajo del ambiente: era un loop permanente que no se oía.
- **`Crank.prefab` y `SeesawLever.prefab` sin grupo.** El volumen maestro no los afectaba.
- **`seesaw_lever_clack.wav` referenciado pero inexistente.** El `SeesawLeverController` ya cae a su
  golpe sintetizado; se quitó la referencia muerta.
- **`fluorescent_light.wav` a −42.5 LUFS.** El clip del GDD venía muy bajo; normalizado a −20.4 LUFS.

## Calibrar la atmósfera sin recompilar (S5-10)

Los tres sonidos del monstruo y de la roca, y el ambiente por tensión, se ajustan desde el Inspector del
`CabinAudioController` en la escena; ninguno vive en código:

| Parámetro | Qué mueve |
|---|---|
| `monsterInteractVolume` (0.70) | El sonido de la interacción del monstruo. |
| `monsterImpactVolume` (0.95) | El golpe metálico de la abolladura. |
| `monsterDeathVolume` (1.00) | La derrota: el aviso más alto de la HU. |
| `rockBreakVolume` (0.85) | La ruptura de los frutos de la roca. |
| `ambientTenseVolume` (0.80) | A dónde sube el ambiente con el monstruo encima. |
| `ambientTensionSmoothSeconds` (1.5) | Cuánto tarda el ambiente en acompañar la tensión. |

La banda es la de siempre: fondo (ambiente 0.45, motor 0.60) < efectos (0.70–0.95) ≤ avisos críticos
(1.00). Si un clip no se oye, se normaliza el WAV antes de subir el fader del grupo (regla 1 de arriba).

## Respiración del oxígeno crítico (S6-08)

`Assets/Audio/SFX/breathing_effect.wav` — clip del diseño (GDD § 12, «Breath Effect»), mono 44.1 kHz,
8.33 s. Suena en bucle mientras el oxígeno está por debajo del 20 % y se corta al salir del estado.
Normalizado en dos pasadas a −23 LUFS; el empalme del bucle salta 13/32768 (≈ −68 dBFS), así que no
necesita recorte ni crossfade. A 0.70 en la fuente queda en −29.1 LUFS: por encima del ambiente y del
motor y por debajo de la alarma (0.85).

## Cercanía del monstruo (S5-19, calibrada de nuevo)

La estática de radio (`ui_static.wav` en bucle, 0.75) se retiró por decisión de producto: era
demasiado —quedaba a −25.3 LUFS, casi al nivel de la alarma− y sonaba a aviso de sensor roto, no a
presencia. En su lugar suena la **respiración asfixiante del monstruo**,
`Assets/Audio/SFX/suffocating_effect.wav` (el clip de 3:05 de la asfixia), en bucle mientras el monstruo
está a **8 m o menos** del vehículo.

- **Radio:** 8 m (`MonsterInterferenceWatcher.DefaultRadius`), calibración del PM; el borde exacto cuenta
  como cerca. La escena lo serializa a 8 y el instalador lo reescribe si vuelve a 15.
- **Nivel:** clip a −23.8 LUFS, fader 0.65 y grupo SFX → **−30.5 LUFS**: 5.2 dB por debajo de la estática
  anterior, por debajo de la respiración crítica (−29.1) y del impacto (−29.9), y por encima del ambiente
  tenso (−33.9) y del motor (−38.9).
- **En bucle, nunca one-shot:** una fuente propia (`interferenceSource`) y `SetInterference` idempotente;
  al salir del radio corta en seco. El watcher sigue siendo provisional: cuando exista el aviso real de
  cercanía (Reacciones 1–5), se borra.
- **El clip de asfixia ya no es la interacción del monstruo:** la Reacción 2 se queda con el provisional
  corto de presencia, para que la misma cama no suene dos veces con offsets distintos.
- `ui_static.wav` sigue en el proyecto para la pantalla sin señal del sensor descartado.

## Ambiente por nivel (Misión 2)

El nivel 2 estrena su propio loop de ambiente: `Assets/Audio/Ambient/ambient_loop_2.wav`, estéreo PCM
44.1 kHz, **36.17 s**, **−23.1 LUFS / −2.86 dBTP**. No se asigna a la escena: lo lleva el prefab de la
Misión 2 (`LevelDefinition.ambientLoop`) y <c>LevelSession</c> lo cambia en el AudioManager al instalar el
nivel; sin loop propio, el controlador vuelve a su ambiente base.

- **Del archivo del diseño:** 36.23 s estéreo 32-bit, −21.62 LUFS, TP −0.28. Ganancia lineal de −1.38 dB
  (sin limitador, para no bombear), `highpass=f=15` (DC −0.0045) y crossfade circular de 60 ms: el canal
  izquierdo terminaba en mitad del contenido (salto 3550 contra un p99 de 75). Queda en 36.17 s con un
  salto de empalme de 69/9, un paso normal de muestra.
- **Nivel:** la escena quedó baja desde el audio base (S1-05): serializaba `ambientVolume 0.35`. Se subió a
  **0.42** (+1.7 dB): los dos loops quedan en **−39.5 / −39.6 LUFS** a ese fader, por debajo de las camas de
  cabina y motor del Inspector (0.42 < 0.45 < 0.50), sin empatar con la cabina como haría 0.45.
- **Regla Sony (ASWG-R001):** el clip queda a **−23.1 LUFS** (dentro de −24 ±2) y **−2.86 dBTP** (bajo el
  techo de −1 dBTP). Subir la cama mueve el fader, no el clip, así que el techo y la diana siguen intactos;
  a −39.6 LUFS la cama queda ~15 dB por debajo de la diana de programa y no la roza.
- **Presencia lejana:** el mismo loop es la presencia de `LevelAtmosphere` del nivel 2 (misma cama, más
  grave y en 3D).

## Alarma del sistema (S6-07)

`Assets/Audio/SFX/alarm_effect.wav` — clip del diseño (GDD § 12, «Alarm Effect»), mono 44.1 kHz, 4.25 s.
Normalizado en dos pasadas a −21 LUFS; el clip tiene un factor de cresta alto, así que su pico queda en
−11.0 dBTP, muy por debajo del techo de −1.5 y sin DC. Un solo clip para los dos disparos (muerte
inminente por oxígeno y choques repetidos contra la misma pared) y `loop = false`: es un aviso puntual.
A 0.85 en la fuente queda en −25.4 LUFS: el punto más alto del proyecto, 3.7 dB sobre la respiración
crítica (−29.1). La música de aviso crítica por oxígeno se retiró (ver más abajo).

Decisión de producto: el golpe de muerte no suena. `death_effect.wav` (mono 44.1 kHz, 6.44 s,
−25.1 LUFS) se retiró del juego —sonaba artificial en el instante de la muerte— y queda sin uso en
`Assets/Audio/SFX/`. La alarma se corta al morir y la partida termina en silencio, sin golpe pregrabado
ni provisional sintetizado.

## Impacto del terreno (S6-06)

`Assets/Audio/SFX/impact_1_effect.wav` y `impact_2_effect.wav` — los dos clips del diseño (GDD § 12,
«Impact 1 Effect» / «Impact 2 Effect»), mono PCM 44.1 kHz, **2.750 s** y **2.220 s**, −25.0 LUFS.

- **Recorte:** el Impact 1 llegó como mono 44.1 kHz 24-bit de 11.02 s con el ataque en 1.50 s (1.45 s de
  retumbe antes) y ~6 s de cola por debajo de −50 dBFS; se recorta desde 1.45 s a 4.20 s. El Impact 2
  llegó estéreo 96 kHz de 4.00 s con 1.8 s de retumbe final inaudible; se recorta a 2.22 s y se pasa a
  mono. Los dos llevan fundido de salida de 0.20 s y `highpass=f=15` para el DC. Reproducir el archivo
  entero haría llegar el golpe **1.45 s tarde** y ocuparía segundos de un sonido que se repite cada 0.5 s.
- **Alternancia:** `PlayImpact()` alterna Impact 1 / Impact 2 choque a choque (`impactPlayed % 2`),
  siempre empezando por el primero, en una voz propia (`impactSource`) con `Stop()` + `Play()`:
  `loop = false` y nunca dos voces encimadas. Con un solo clip asignado suena ese en cada choque.
- **Balance:** `impactVolume = 0.80` → **−29.9 LUFS**: 9.0 dB sobre el ambiente y el motor (−38.9 y
  −38.9), 4.0 dB sobre el ambiente tenso (−33.9), 0.8 dB bajo la respiración crítica (−29.1) y 4.5 dB
  bajo la alarma (−25.4). La escalera de faders queda 0.45 ambiente < 0.60 motor < 0.70
  interfaz/respiración < **0.80 impacto** < 0.85 alarma.
- **Sin provisional:** si los clips faltan no suena nada. `TerrainAudioPlaceholders` sigue vivo porque su
  `Crash` sirve al estruendo de la caída y su `Impact` al chasquido del balancín y al golpe del monstruo
  como último recurso; ninguno está en el alcance de esta HU.

## Cadena del foco colgante (S6-03)

`Assets/Audio/SFX/chain_rattle_1_effect.wav` y `chain_rattle_2_effect.wav` — del clip del diseño (GDD § 12,
«Chain Rattle Effect»). El archivo entregado dura **18.482 s** (estéreo 96 kHz 24-bit, −24.57 LUFS) y
contiene **cinco tintineos** separados por silencio: 0.25–1.30, 3.29–4.22, 7.00–8.67, 10.36–14.34 y
16.26–18.13. Reproducirlo entero pondría un tintineo de 18 s con cuatro silencios dentro cada vez que el
foco se mece, así que se extrajeron **dos** de **0.80 s**: 7.00→7.78 (el de ataque más fuerte: −32.2 dBFS
en los primeros 50 ms, 74 % de su energía en el primer 30 %) y 16.23→17.03.

- **Recorte:** `atrim` a 0.80 s, `asetpts=N/SR/TB`, `highpass=f=15` para el DC, fundido de entrada de 5 ms
  y de salida de 200 ms (st=0.60). Primer y último sample a 0, sin clic de empalme.
- **Nivel:** ganancia lineal a **−26.0 LUFS** (medido: −25.98 y −26.02), TP **−11.46** y **−9.59 dBTP**,
  DC 0.000000. Mono PCM 44.1 kHz.
- **Disparo:** no es un temporizador ni una cama. `HangingLampRattle` lee el ángulo del foco, calcula su
  *excursión* (media rápida de 0.06 s menos media lenta de 0.45 s) y dispara cuando supera **9°**, con
  pico-sostén de 0.2 s y cadencia máxima de **un tintineo cada 0.8 s**. Medido sobre el rig de pruebas:
  0 tintineos en 10 s de crucero a 5 m/s, 0 con el foco asentado en pendiente, y 1–4 por frenada, giro,
  aceleración o entrada en pendiente.
- **Balance:** volumen **0.65–0.75** según la intensidad → **−32.7 a −31.5 LUFS**: 6.2–7.4 dB sobre el
  motor (−38.9) y el ambiente calmado (−38.9), 1.2–2.4 dB sobre el ambiente tenso (−33.9), y por debajo
  de la respiración crítica (−29.1), el impacto (−29.9) y la alarma (−25.4). El recorrido de volumen es
  corto a propósito (1.2 dB): la intensidad se nota sobre todo en **cuántas veces** tintinea. En el fader
  empata con la respiración de cercanía del monstruo (0.65, −30.5 LUFS): el GDD no ordena esos dos
  efectos entre sí, y los dos quedan por debajo de la alarma (0.85).
- **Alternancia:** los dos clips se alternan tintineo a tintineo en una sola voz (`chainRattleSource`),
  `loop = false` siempre. Sin clips del diseño no suena nada: no se sintetiza un sustituto.

## Chirrido del sillón (S6-04)

`Assets/Audio/SFX/chair_squeak_1_effect.wav`, `chair_squeak_2_effect.wav` y `chair_squeak_3_effect.wav`
— tres variaciones del clip del diseño (GDD § 12, «Old Chair Squeaks Effect»), mono PCM 44.1 kHz,
**0.40 s**, **0.56 s** y **0.49 s**, las tres a **−26.0 LUFS**.

- **Recorte:** el archivo del diseño llegó como un montaje de **6.92 s** (mono 44.1 kHz, −27.0 LUFS, pico
  −0.71 dBFS) con tres chirridos separados por silencio (0–0.29, 0.60–2.25, 3.81–6.13). Reproducirlo
  entero pondría siete segundos de sonido con dos silencios dentro por cada giro, así que se recortan tres
  trozos de dentro del propio montaje, cada uno en un valle natural del nivel:
  `0.60→1.00` (ataque pleno, TP **−4.34 dBTP**, DC 0.000003), `1.27→1.83` (más sostenido, TP **−4.61**,
  DC −0.000002) y `5.54→6.03` (más alto y entrecortado, TP **−4.65**, DC −0.000007). Fundidos de 5 ms y
  10–20 ms y `highpass=f=15`; primer y último sample a 0.
- **El Moaning Chair no entra.** El GDD lista dos sonidos de sillón, pero el PM descartó el segundo al
  oírlo. La variedad sale de las **tres variaciones del mismo montaje**, no de un segundo archivo.
- **Rotación:** `PlayChairSqueak()` rota las tres en una sola voz (`chairSqueakSource`,
  `loop = false`), 1 → 2 → 3 → 1, así que dos giros seguidos nunca suenan igual y el orden es el mismo en
  cada partida. Sin clips no suena nada: no se sintetiza un sustituto.
- **Disparo:** `ChairSqueakAudio` lee el yaw del sillón en `CabinCameraLook.ViewYaw` (propiedad de solo
  lectura, `baseYaw + localOffset.x`) y dispara por su **velocidad angular**: arranque **8 °/s**,
  liberación **3 °/s**, rearme **0.15 s**, fundido de corte **0.08 s**. Medido sobre el amortiguado real de
  la cámara a 60 fps: roce de 1° en 0.3 s → **3.3 °/s** (silencio), barrido de 18° en 0.3 s → **60 °/s**,
  giro de 90° entre paredes → **550 °/s**. Un chirrido por episodio de giro; el rearme se cuenta desde que
  la vista se detiene, no desde que el clip termina.
- **Balance:** volumen **0.45** → **−35.9 LUFS**: 3.0 dB sobre el motor (−38.9) por ser un transitorio
  corto, y en el fader empata con el ambiente (0.45) y queda por debajo de la cabina (0.55), el motor
  (0.60), la cadena (0.65), la interfaz (0.70), el impacto (0.80) y la alarma (0.85).

## Pendiente para la mezcla final

Los sonidos que aún se sintetizan en código (`OxygenAudioPlaceholders` para la respiración de
respaldo —solo si `breathingClip` falta—, `TerrainAudioPlaceholders`, `FlowAudioPlaceholders`), no son
archivos, así que `loudnorm` no los mide. Sus amplitudes van de 0.45 a 0.8 sobre la envolvente, con
`Mathf.Clamp` a ±1, así que no saturan, pero su balance fino es parte de la mezcla final del juego —
fuera del alcance de S5-17.

## Enlaces

- Sony ASWG-R001: <https://github.com/Sony-ASWG/Loudness>
- Wwise, *Mastering a Game with Wwise Part 1*: <https://www.audiokinetic.com/en/blog/mastering-a-game-with-wwise-part1/>
- ITU-R BS.1770 (base de la medición LUFS / dBTP)
- EBU R128 (misma familia de recomendaciones)
- Tim Reichert, *Your game is too loud!*: <https://tim-reichert.com/your-game-is-too-loud/>