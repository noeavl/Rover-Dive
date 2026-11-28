# S6-07 — La alarma del sistema: el aviso más desagradable

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que la alarma del diseño sustituya a la alarma sintetizada que hoy suena en el juego y dispare en los dos momentos que avisan antes de matar —la muerte inminente por oxígeno y los choques repetidos contra la misma pared—, una sola vez por aviso y por encima del resto de la mezcla.

**Architecture:** El enganche del oxígeno ya existe: `VehicleOxygenController.ApplyIncrement()` llama a `CabinAudioController.PlayAlarm(float)` en la novena subida consecutiva, sobre una fuente dedicada (`alarmSource`). Esta HU **quita** el clip sintetizado de `OxygenAudioPlaceholders.Alarm()` y pone el clip del diseño como única alarma, con `PlayAlarm()` sin duración sintética. El segundo disparador —choques repetidos contra la misma pared— **no existe en el código**: se añade un vigía de solo lectura (`WallCrashAlarmWatcher`) que escucha las colisiones del vehículo, filtra los contactos de pared y llama a la misma `PlayAlarm()`; no toca `VehicleTerrainGuard`, ni sus enfriamientos, ni los umbrales del oxígeno. La escena se cablea con un instalador re-ejecutable.

**Tech Stack:** Unity 6000.0.83f1, C#, `AudioSource` / `AudioMixerGroup` (grupo `SFX` de `RoverAudioMixer.mixer`), NUnit EditMode, ffmpeg `loudnorm`.

**Spec:** `~/Documents/rover-dive/user-stories/s6.md` § S6-07; GDD § 12 «Alarma (Sistema Único)» (`concept-definition.md:843`); GDD 16.8.1 (alarma del noveno incremento).

## Global Constraints

- Épica M-05; Sprint S6 (colchón 30/11–04/12); **1 SP**; asignado Noé; revisor Tobias. Rama `feature/S6-07-alarma-sistema` (base `main`, merge-base `6aa9eae`).
- **Máximo 2 SP por HU** (SCRUM.md). Esta HU es 1 SP: no crece.
- **La HU es autosuficiente**: los IDs de otras HUs solo viven en `Bloqueada por`, `Desbloquea a` y `Alcance (Fuera)`; nunca en el cuerpo.
- **Regla 1:** un solo clip para los dos casos (oxígeno y choques repetidos).
- **Regla 2:** aviso puntual: `loop = false`, suena una vez y se acaba; no se repite en bucle ni se queda sonando.
- **Regla 3:** por encima de la música de aviso (aún inexistente), del ambiente y del motor: es el aviso más importante del juego. En esta HU se ancla al orden de volúmenes y al nivel resultante medido.
- **Regla 4:** esta HU **no cambia** los umbrales de oxígeno ni las reglas de los choques; solo les pone voz. El oxígeno sigue disparando en la 9.ª subida consecutiva (`oxygenAlarmIncrementCount`); la guardia de terreno no se modifica.
- **Clip de origen:** `~/Downloads/alarm_effect.mp3`, 4.248 s, 2 canales, 48 kHz, 256 kbps. Destino: `Assets/Audio/SFX/alarm_effect.wav`, **mono, PCM 16-bit, 44.1 kHz**, normalizado a **−21.0 LUFS / TP −11.0 dBTP** con `loudnorm` en dos pasadas (medido en la conversión: −21.00 LUFS, TP −10.95, pico −11.26 dBFS, DC 0.000000, sin muestras planas).
- **Volumen en la fuente:** `alarmVolume = 0.85`, ya serializado en `SampleScene` (línea 1511). Resultante con el master a −3 dB: −21.0 + 20·log10(0.85) − 3 ≈ **−25.4 LUFS**, el punto más alto del proyecto: 3.7 dB sobre la respiración crítica (−29.1) y 2.7 dB sobre la muerte (−28.1); por debajo del fader de muerte (1.0), que sigue siendo el golpe final.
- **Instalador re-ejecutable, nunca YAML a mano.** `.meta` obligatorio en todo archivo nuevo (`.cs`, `.wav`); `git status` limpio antes de stagear.
- **Pruebas por cableado, no por audio audible** (en batchmode no hay dispositivo de salida): qué fuente, qué clip, `loop`, volumen, grupo del mixer y cuántas voces.
- **No retocar clips de otras HUs.** Si aparece un clip ajeno mal nivelado, es un hallazgo para el PM, no una edición silenciosa.

## Review Focus

Cinco clases de entrada/fallo que la historia implica y que ningún test cubre hoy; cada una se ancla a la tarea que posee el código.

1. **La alarma está sonando y el jugador muere** (oxígeno a 0): la alarma se corta y no tapa el golpe de muerte. → Task 2.
2. **Choques que no son «la misma pared»**: dos choques, tres paredes distintas o tres choques separados por más de la ventana no deben hacer sonar nada; la alarma se usa lo menos posible (Escenario 4). → Task 3.
3. **Contactos que no son pared**: el suelo, las rampas y el monstruo no cuentan como choque de pared, aunque el vehículo se mueva contra ellos todo el rato. → Task 3.
4. **El vehículo se destruye con la alarma sonando** (caída o monstruo): la alarma se corta en vez de seguir sobre el estruendo y el fundido de 2.5 s. → Task 3.
5. **El clip falta o el instalador no se corrió**: el juego no lanza, la partida sigue y **no** suena la alarma sintetizada que esta HU elimina (silencio visible, no un sonido distinto que oculte el fallo). → Task 2.

## Decisión explícita (supuesto del spec que no se cumple)

- El supuesto «el juego ya distingue… los choques repetidos» es **falso**: no existe contador de choques en ningún script. Lo único que hay es `VehicleTerrainGuard.ObstacleHit` (solo rocas marcadas con `TerrainObstacle`, con enfriamiento de 0.5 s) y ninguna regla mata por repetir una pared. El GDD menciona el caso **una sola vez**, en la fila de la alarma (`concept-definition.md:843`), sin umbral.
- **Mecanismo usado (sustitución, no invención de mecánica):** `WallCrashAlarmWatcher`, un componente que **observa** las colisiones del vehículo (`OnCollisionEnter`), descarta suelos y rampas por la normal del contacto (|n.y| ≥ 0.5), descarta cuerpos con `Rigidbody` (el monstruo) y cuenta choques contra el **mismo collider** dentro de una ventana. No modifica la guardia, ni sus enfriamientos, ni el daño. Su única salida es `CabinAudioController.PlayAlarm()`.
- **Hook expuesto:** `public bool RegisterHit(Collider other, Vector3 contactNormal, float now)` (probable en EditMode sin reloj de audio) y los campos serializados `hitsToWarn`, `burstWindowSeconds`, `minWallNormalY`, calibrables desde el Inspector del vehículo. No hay HU posterior que lo suba: S6-07 es la última del sprint.
- **Pendiente de ratificación del PM (Noé):** los valores propuestos son **3 impactos sobre la misma pared dentro de 8 s**, una alarma por ráfaga (tras sonar, la cuenta vuelve a cero). El GDD no trae número; la HU prohíbe cambiarlo por su cuenta, así que estos valores son la propuesta del plan y el PM los ratifica o los cambia antes de implementar.
- **Hallazgo para el PM:** la regla que hace letal el siguiente choque contra la pared («la próxima vez que lo haga se acabó la partida») **tampoco existe** y queda fuera de esta HU. La alarma avisa; la muerte por choques repetidos es una HU aparte que hoy no está en el sprint.
- **Segunda decisión:** el GDD 16.8.1 dice que la alarma del oxígeno dura 5 s, pero el clip del diseño dura 4.248 s. El sonido audible pasa a durar lo que dura el clip; `oxygenAlarmSeconds = 5` se conserva porque es el valor que viaja en `AlarmTriggered` y que fija la prueba del noveno incremento. `PlayAlarm()` deja de recibir duración: un parámetro que ya no dimensiona nada es una trampa para el siguiente lector.

---

### Task 1: El clip del diseño, su importación y su asignación en la escena

**Files:**
- Create: `Assets/Audio/SFX/alarm_effect.wav` (+ `.meta`)
- Create: `Assets/Scripts/Editor/AlarmClipInstaller.cs` (+ `.meta`)
- Create: `Assets/Tests/Editor/AlarmAudioTests.cs` (+ `.meta`)
- Modify: `docs/audio-levels-reference.md` (fila de la tabla)

**Interfaces:**
- Consumes: nada previo (primera tarea).
- Produces: `AlarmClipInstaller.ClipPath` (const `string` = `"Assets/Audio/SFX/alarm_effect.wav"`); `public static void ConfigureClip()`; `public static void InstallInSampleScene()`; `public static CabinAudioController InstallInScene(Scene scene)`.

- [ ] **Step 1: Escribe los tests que fallan (clip, importación y asignación en escena)**

```csharp
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>S6-07 — La alarma del sistema: clip del diseño, instalador y disparo.</summary>
public class AlarmAudioTests
{
    // ── Task 1: clip e instalador ────────────────────────────────────────

    [Test]
    public void DesignClip_IsMonoPcm44k_AndPunctual()
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AlarmClipInstaller.ClipPath);
        Assert.IsNotNull(clip, "Falta " + AlarmClipInstaller.ClipPath);
        Assert.AreEqual(1, clip.channels, "mono");
        Assert.AreEqual(44100, clip.frequency, "44.1 kHz");
        Assert.Greater(clip.length, 4.0f, "el clip del diseño dura 4.25 s");
        Assert.Less(clip.length, 4.5f, "es un aviso puntual, no una cama de minutos");
    }

    [Test]
    public void DesignClip_IsNormalizedBelowFullScale()
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AlarmClipInstaller.ClipPath);
        var data = new float[clip.samples];
        Assert.IsTrue(clip.GetData(data, 0), "no se pudo leer el clip");

        float peak = 0f;
        foreach (float sample in data) peak = Mathf.Max(peak, Mathf.Abs(sample));

        Assert.Less(peak, 0.9f, "el pico debe quedar por debajo de −1 dBFS");
    }

    // … los dos tests de importación y de escena, descritos justo debajo
}
```

`ConfigureClip_LeavesTheImporterAsOneShotReady` y la asignación en escena se copian literales de
`OxygenBreathingAudioTests` (`ConfigureClip_LeavesTheImporterAsLoopReadySfx` y
`SampleScene_HasTheBreathingClipAssignedToTheAudioManager`): cambia la ruta por
`AlarmClipInstaller.ClipPath`, el nombre del test, y en el de escena la pareja de aserciones por:

```csharp
    Assert.That(scene, Does.Contain("alarmClip: {fileID: 8300000, guid: " + guid),
        "alarmClip sin asignar en CabinAudioController");
    Assert.That(scene, Does.Contain("alarmVolume: 0.85"),
        "el fader de la alarma se queda en 0.85: es el aviso más alto");
```

- [ ] **Step 2: Corre el test y verifica que falla**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "AlarmAudioTests"`
Expected: FAIL — `AlarmClipInstaller` no existe (error de compilación CS0103).

- [ ] **Step 3: Convierte y normaliza el clip en dos pasadas**

Convierte primero a mono 44.1 kHz y **mide ese archivo** (el downmix cambia el loudness):

```bash
FF=~/.hermes/tools/ffmpeg-9.0.1-darwin-arm64/ffmpeg
"$FF" -y -hide_banner -i ~/Downloads/alarm_effect.mp3 -ac 1 -ar 44100 -c:a pcm_s16le "$TMPDIR/s607_raw.wav"
"$FF" -hide_banner -nostats -i "$TMPDIR/s607_raw.wav" \
  -af loudnorm=I=-21:TP=-1.5:print_format=json -f null -
# medido: input_i −23.34 · input_tp −13.29 · input_lra 0.60 · input_thresh −33.53 · target_offset 2.21
```

Segunda pasada con esos valores y `linear=true` (ganancia, sin dinámica):

```bash
"$FF" -y -hide_banner -i "$TMPDIR/s607_raw.wav" \
  -af "loudnorm=I=-21:TP=-1.5:LRA=11:measured_I=-23.34:measured_TP=-13.29:measured_LRA=0.60:measured_thresh=-33.53:offset=2.21:linear=true" \
  -ar 44100 -ac 1 -c:a pcm_s16le "Assets/Audio/SFX/alarm_effect.wav"
"$FF" -hide_banner -nostats -i "Assets/Audio/SFX/alarm_effect.wav" \
  -af loudnorm=I=-21:TP=-1.5:print_format=json -f null - 2>&1 | grep input_i
# esperado: input_i ≈ −21.00
```

Si la primera pasada imprime otros números (otra versión de ffmpeg), usa **esos** en `measured_*`; el resultado esperado sigue siendo −21.0 ±0.2 LUFS. Verifica también que el archivo quedó mono 44.1 kHz PCM 16-bit (`afinfo Assets/Audio/SFX/alarm_effect.wav`).

- [ ] **Step 4: Implementa el instalador**

`AlarmClipInstaller` sigue el patrón exacto de `OxygenBreathingInstaller` (que a su vez copia a `RadarSoundInstaller`): `ConfigureClip()` idempotente con `AssetImporter.GetAtPath`, `loadType = DecompressOnLoad`, `compressionFormat = PCM`, `sampleRateSetting = OverrideSampleRate`, `sampleRateOverride = 44100`, `preloadAudioData = true` (**dentro de `defaultSampleSettings`**, no en `AudioImporter`: en Unity 6 la propiedad vieja es CS0619 y tumba la compilación), `forceToMono = true`, `loadInBackground = false`, `SaveAndReimport()`; `InstallInScene(Scene)` con `FindFirstObjectByType<CabinAudioController>()`, asigna `alarmClip` por `SerializedObject` (si la propiedad o el controlador no existen, `Debug.LogError` y `null`), `ApplyModifiedProperties()` + `EditorUtility.SetDirty`; `InstallInSampleScene()` abre `Assets/Scenes/SampleScene.unity`, llama `InstallInScene`, `MarkSceneDirty` + `SaveScene`. Añade `[MenuItem("Tools/Rover-Dive/Audio/Importar alarma del sistema")]` para `ConfigureClip` y `[MenuItem("Tools/Rover-Dive/Audio/Instalar alarma del sistema en SampleScene")]` para `InstallInSampleScene`.

- [ ] **Step 5: Corre el instalador y verifica la asignación por GUID**

En batchmode (cierra el editor si está abierto: mantiene el lock del proyecto):

```bash
pgrep -fl "Unity.app/Contents/MacOS/Unity"    # esperado: vacío
"/Applications/Unity/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath "$HOME/Rover Dive" \
  -executeMethod AlarmClipInstaller.InstallInSampleScene -quit -logFile "$TMPDIR/s6-07-install.log"
grep -n "alarmClip:" "Assets/Scenes/SampleScene.unity"   # esperado: guid del .wav, no fileID: 0
```

- [ ] **Step 6: Corre el test y verifica que pasa; documenta la medición**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "AlarmAudioTests"`
Expected: PASS (los cuatro tests de Task 1).

En `docs/audio-levels-reference.md`, añade a la tabla:

```markdown
| `Assets/Audio/SFX/alarm_effect.wav` | −21.0 | −11.0 | 0.85 | SFX | −25.4 LUFS |
```

y una nota «Alarma del sistema (S6-07)»: clip mono 44.1 kHz de 4.25 s, normalizado en dos pasadas a −21 LUFS (crest factor alto: el pico queda en −11 dBTP, muy por debajo del techo de −1.5 y sin DC), un solo clip para los dos disparos, `loop = false`; a 0.85 en la fuente queda en −25.4 LUFS, el punto más alto del proyecto, 3.7 dB sobre la respiración crítica y 2.7 dB sobre la muerte.

- [ ] **Step 7: Commit**

```bash
git add Assets/Audio/SFX/alarm_effect.wav Assets/Audio/SFX/alarm_effect.wav.meta \
        Assets/Scripts/Editor/AlarmClipInstaller.cs Assets/Scripts/Editor/AlarmClipInstaller.cs.meta \
        Assets/Tests/Editor/AlarmAudioTests.cs Assets/Tests/Editor/AlarmAudioTests.cs.meta \
        Assets/Scenes/SampleScene.unity docs/audio-levels-reference.md
git commit -m "feat(S6-07): clip de la alarma del diseño + instalador de escena"
```

---

### Task 2: `PlayAlarm()` sin provisional, el corte en la muerte y el balance

**Files:**
- Modify: `Assets/Scripts/Audio/CabinAudioController.cs` (`PlayAlarm`, docstrings, límites de fuente)
- Modify: `Assets/Scripts/Audio/OxygenAudioPlaceholders.cs` (borrar la alarma sintetizada)
- Modify: `Assets/Scripts/Vehicle/VehicleOxygenController.cs:245-253` (llamada sin duración, log)
- Modify: `Assets/Tests/Editor/VehicleOxygenControllerTests.cs` (nombre de la prueba de la alarma)
- Test: `Assets/Tests/Editor/AlarmAudioTests.cs`
- Modify: `docs/audio-levels-reference.md` (nota y «Pendiente para la mezcla final»)

**Interfaces:**
- Consumes: `alarmClip`, `alarmSource`, `alarmVolume` (0.85), `sfxGroup`, `EnsureLifeSupportSources()`; `VehicleOxygenController.Tick(float)`, `.Config`, `.Initialize()`, `.RandomRange`; `CabinAudioController.Instance` (fijado en `Awake`).
- Produces: `public void PlayAlarm()` (sin parámetros; one-shot del clip del diseño, reinicia la misma voz); `public float AlarmVolume => alarmVolume;` (0.85); `public void StopAlarm()` sin cambios. `OxygenAudioPlaceholders` deja de exponer `Alarm(float)`.

- [ ] **Step 1: Escribe los tests que fallan (one-shot, una voz, muerte, silencio, banda, ruteo)**

Añade al mismo archivo, antes de la llave final:

```csharp
    // ── Task 2: la alarma en el controlador ──────────────────────────────

    [Test]
    public void PlayAlarm_PlaysTheDesignClipOnce_OnItsDedicatedVoice()
    {
        var root = new GameObject("Audio_S6-07_Test");
        var audio = root.AddComponent<CabinAudioController>();
        EnsureAwake(audio);
        AssignClip(audio, LoadDesignClip());

        audio.PlayAlarm();

        AudioSource voice = Voice(audio);
        Assert.IsNotNull(voice, "la alarma debe sonar en su fuente dedicada");
        Assert.AreEqual(LoadDesignClip(), voice.clip, "debe sonar el clip del diseño");
        Assert.IsFalse(voice.loop, "aviso puntual: no se repite en bucle");
        Assert.IsTrue(voice.isPlaying, "la alarma debe estar sonando");
        Assert.AreEqual(0.85f, voice.volume, 1e-3f, "volumen del diseño (0.85)");
        Object.DestroyImmediate(root);
    }

    [Test]
    public void PlayAlarm_Twice_ReusesOneVoice_AndNeverStacks()
    {
        var root = new GameObject("Audio_S6-07_Test");
        var audio = root.AddComponent<CabinAudioController>();
        AssignClip(audio, LoadDesignClip());

        audio.PlayAlarm();
        AudioSource first = Voice(audio);
        audio.PlayAlarm();

        Assert.AreSame(first, Voice(audio), "una sola voz en serie");
        Assert.AreEqual(1, CountSourcesUsing(audio, LoadDesignClip()), "no se encima otra alarma");
        Object.DestroyImmediate(root);
    }

    [Test]
    public void WithoutTheDesignClip_StaysSilentAndDoesNotThrow()
    {
        var root = new GameObject("Audio_S6-07_Test");
        var audio = root.AddComponent<CabinAudioController>();

        Assert.DoesNotThrow(() => audio.PlayAlarm(), "sin clip la partida sigue");
        AudioSource voice = Voice(audio);
        Assert.IsTrue(voice == null || !voice.isPlaying,
            "sin clip no suena una alarma sintetizada: esa alarma ya no existe");
        Object.DestroyImmediate(root);
    }

    [Test]
    public void Death_CutsTheAlarmBeforeTheDeathHit()
    {
        var root = new GameObject("Audio_S6-07_Test");
        var audio = root.AddComponent<CabinAudioController>();
        EnsureAwake(audio);
        AssignClip(audio, LoadDesignClip());
        VehicleOxygenController oxygen = NewOxygen();

        for (int i = 0; i < 9; i++) oxygen.Tick(10f);   // novena subida: suena la alarma
        Assert.IsTrue(Voice(audio).isPlaying, "la alarma debía estar sonando en el noveno incremento");

        oxygen.Tick(5000f);                             // el tanque llega a 0: muerte
        Assert.IsFalse(Voice(audio).isPlaying, "la alarma no debe seguir sobre el golpe de muerte");

        Object.DestroyImmediate(oxygen.gameObject);
        Object.DestroyImmediate(root);
    }

    [Test]
    public void Volumes_AlarmIsTheLoudestInterfaceWarning_BelowTheDeathFader()
    {
        var root = new GameObject("Audio_S6-07_Test");
        var audio = root.AddComponent<CabinAudioController>();

        Assert.AreEqual(0.85f, audio.AlarmVolume, 1e-3f);
        Assert.Greater(audio.AlarmVolume, audio.BreathingVolume, "por encima de la respiración");
        Assert.Greater(audio.AlarmVolume, ReadVolume(audio, "interferenceVolume"), "por encima de la estática");
        Assert.Greater(audio.AlarmVolume, audio.RadarVolume, "por encima del radar");
        Assert.Greater(audio.AlarmVolume, audio.UiVolume, "por encima de los avisos de minijuego");
        Assert.Greater(audio.AlarmVolume, ReadVolume(audio, "fluorescentVolume"), "por encima del zumbido");
        Assert.Greater(audio.AlarmVolume, audio.AmbientVolume, "por encima del ambiente");
        Assert.Greater(audio.AlarmVolume, audio.EngineVolume, "por encima del motor");
        Assert.Less(audio.AlarmVolume, ReadVolume(audio, "deathVolume"), "por debajo del golpe de muerte");

        Object.DestroyImmediate(root);
    }

    [Test]
    public void AlarmSource_RoutesToTheSfxGroup_LikeTheRestOfTheInterface()
    {
        var root = new GameObject("Audio_S6-07_Test");
        var audio = root.AddComponent<CabinAudioController>();
        AssignClip(audio, LoadDesignClip());

        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Scripts/Audio/RoverAudioMixer.mixer");
        Assert.IsNotNull(mixer, "falta el mixer del proyecto");
        AudioMixerGroup[] groups = mixer.FindMatchingGroups("SFX");
        Assert.Greater(groups.Length, 0, "el mixer debe tener un grupo SFX");
        AssignSfxGroup(audio, groups[0]);

        audio.PlayAlarm();
        AudioSource voice = Voice(audio);
        Assert.AreEqual(groups[0], voice.outputAudioMixerGroup, "la alarma debe ir al grupo SFX");
        Assert.AreEqual(0f, voice.spatialBlend, 1e-3f, "es un sonido de cabina, no del mundo");

        Object.DestroyImmediate(root);
    }
```

Utilidades (al final del archivo, antes del `TearDown`): `EnsureAwake`, `ClearSingleton`, `LoadDesignClip`, `NewOxygen` (capacidad 1000 u, umbral crítico 200 u, **intervalo de subida 10 s** con `RandomRange = (min, max) => 10f` y `Initialize()`, para que nueve `Tick(10f)` encadenen nueve incrementos), `AssignClip` (propiedad `alarmClip`), `AssignSfxGroup` (propiedad `sfxGroup`), `Voice` (campo `alarmSource`), `ReadVolume(field)`, `CountSourcesUsing`. Cópialas de `OxygenBreathingAudioTests` cambiando `breathingClip`/`breathingSource` por `alarmClip`/`alarmSource` y el intervalo de `NewOxygen` (allí es 100000 s para probar el umbral sin incrementos).

- [ ] **Step 2: Corre los tests y verifica que fallan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "AlarmAudioTests"`
Expected: FAIL — `AudioClip` argumento de menos en `PlayAlarm` (CS1501) y `CabinAudioController.AlarmVolume` no existe.

- [ ] **Step 3: Implementa `PlayAlarm()` sin duración y expón su volumen**

En `CabinAudioController`, `PlayAlarm` queda así (misma fuente dedicada, sin parámetro de duración):

```csharp
/// <summary>
/// Alarma del sistema (S6-07, GDD § 12): un solo clip para la muerte inminente por oxígeno y para los
/// choques repetidos contra la misma pared. Es un aviso puntual en su propia fuente y no por
/// <see cref="PlaySFX"/>: dura varios segundos, debe poder cortarse en la muerte y no puede encimar
/// voces si se dispara dos veces. Ya no se sintetiza nada: si falta el clip, no suena (un silencio
/// visible es preferible a otra alarma distinta que oculte el fallo de importación).
/// </summary>
public void PlayAlarm()
{
    EnsureLifeSupportSources();
    if (alarmSource == null || alarmClip == null)
    {
        return;
    }

    alarmSource.Stop();
    alarmSource.clip = alarmClip;
    alarmSource.loop = false;
    alarmSource.volume = alarmVolume;
    alarmSource.Play();
}
```

Añade junto a los demás volúmenes públicos: `public float AlarmVolume => alarmVolume;` con el docstring «Volumen de la alarma (S6-07): el aviso más alto del proyecto, por debajo del fader de muerte.»

- [ ] **Step 4: Borra la alarma sintetizada de `OxygenAudioPlaceholders`**

En `OxygenAudioPlaceholders.cs`: borra el campo `alarm`, `alarmSeconds`, el método `Alarm(float)` y `BuildAlarm(...)`; reescribe el resumen de la clase para que hable solo de la respiración y del golpe de muerte (la alarma «ya tiene clip de diseño y no se sintetiza»). No queda ninguna referencia a `OxygenAudioPlaceholders.Alarm` en el proyecto (`grep -rn "Placeholders.Alarm" Assets --include=*.cs` debe salir vacío).

- [ ] **Step 5: Cambia la llamada en el controlador de oxígeno**

En `VehicleOxygenController.ApplyIncrement()`: deja `float seconds = Config.oxygenAlarmSeconds;` (lo siguen usando el evento `AlarmTriggered` y el log), cambia `CabinAudioController.Instance.PlayAlarm(seconds);` por `CabinAudioController.Instance.PlayAlarm();` y ajusta el log a «ALARMA: {consecutiveIncrements} subidas consecutivas sin reinicio». No toques `alarmFired`, ni el umbral, ni `AlarmTriggered`.

En `VehicleOxygenControllerTests`, renombra `TheAlarmSoundsForFiveSecondsOnTheNinthIncrement` a `TheAlarmFiresOnTheNinthIncrement_AndAnnouncesTheConfiguredSeconds`: el `Assert.AreEqual(5f, alarms[0])` se queda (el evento anuncia el valor configurado, que es el contrato del noveno incremento) pero el nombre ya no promete una duración audible, que ahora la fija el clip del diseño (4.25 s).

- [ ] **Step 6: Corre los tests y verifica que pasan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "AlarmAudioTests|VehicleOxygenControllerTests|OxygenBreathingAudioTests"`
Expected: PASS. Los tests del oxígeno y de la respiración siguen verdes: no se tocó ningún umbral.

- [ ] **Step 7: Actualiza la referencia de niveles**

En `docs/audio-levels-reference.md`, en «Pendiente para la mezcla final», quita la alarma de la lista de sonidos sintetizados (queda el golpe de muerte y los placeholders de terreno y flujo) y añade una línea: la alarma ya es un archivo medido (−21.0 LUFS, 4.25 s) y su resultante de −25.4 LUFS queda por encima de la respiración y de la muerte; la música de aviso crítica aún no existe y se re-medirá en la mezcla final.

- [ ] **Step 8: Commit**

```bash
git add Assets/Scripts/Audio/CabinAudioController.cs \
        Assets/Scripts/Audio/OxygenAudioPlaceholders.cs \
        Assets/Scripts/Vehicle/VehicleOxygenController.cs \
        Assets/Tests/Editor/VehicleOxygenControllerTests.cs \
        Assets/Tests/Editor/AlarmAudioTests.cs docs/audio-levels-reference.md
git commit -m "feat(S6-07): la alarma del diseño sustituye a la sintetizada y se corta en la muerte"
```

---

### Task 3: El vigía de choques repetidos contra la misma pared

**Files:**
- Create: `Assets/Scripts/Audio/WallCrashAlarmWatcher.cs` (+ `.meta`)
- Modify: `Assets/Scripts/Editor/AlarmClipInstaller.cs` (instala el vigía en la escena)
- Test: `Assets/Tests/Editor/AlarmAudioTests.cs`

**Interfaces:**
- Consumes: `CabinAudioController.PlayAlarm()`, `.StopAlarm()`, `.Instance`; `VehicleTerrainGuard.Destroyed` (`event Action<VehicleTerrainGuard>`); `Time.time`.
- Produces: `public class WallCrashAlarmWatcher : MonoBehaviour` con `[SerializeField] int hitsToWarn = 3`, `[SerializeField] float burstWindowSeconds = 8f`, `[SerializeField] float minWallNormalY = 0.5f`; `public bool RegisterHit(Collider other, Vector3 contactNormal, float now)` (devuelve true si disparó la alarma); `public void Bind(VehicleTerrainGuard guard)` (idempotente, re-suscribe); `public int Streak { get; }` (lectura para pruebas).

- [ ] **Step 1: Escribe los tests que fallan (tres choques, paredes distintas, ventana, filtros, destrucción, escena)**

```csharp
    // ── Task 3: choques repetidos contra la misma pared ──────────────────

    [Test]
    public void ThirdHitOnTheSameWall_SoundsTheAlarmOnce()
    {
        var root = new GameObject("Audio_S6-07_Test");
        var audio = root.AddComponent<CabinAudioController>();
        EnsureAwake(audio);
        AssignClip(audio, LoadDesignClip());
        WallCrashAlarmWatcher watcher = NewWatcher();
        Collider wall = NewWall("Pared_Test");

        Assert.IsFalse(watcher.RegisterHit(wall, Vector3.forward, 10f), "un choque no avisa");
        Assert.IsFalse(watcher.RegisterHit(wall, Vector3.forward, 11f), "dos choques no avisan");
        Assert.IsTrue(watcher.RegisterHit(wall, Vector3.forward, 12f), "el tercero dispara la alarma");

        Assert.IsTrue(Voice(audio).isPlaying, "la alarma debe estar sonando");
        Assert.AreEqual(LoadDesignClip(), Voice(audio).clip, "el mismo clip del diseño");

        Object.DestroyImmediate(watcher.gameObject);
        Object.DestroyImmediate(root);
    }

    [Test]
    public void ThreeHitsOnDifferentWalls_DoNotSound()
    {
        WallCrashAlarmWatcher watcher = NewWatcher();
        Assert.IsFalse(watcher.RegisterHit(NewWall("A"), Vector3.forward, 10f));
        Assert.IsFalse(watcher.RegisterHit(NewWall("B"), Vector3.forward, 11f));
        Assert.IsFalse(watcher.RegisterHit(NewWall("C"), Vector3.forward, 12f), "no es la misma pared");
        Object.DestroyImmediate(watcher.gameObject);
    }

    [Test]
    public void ThreeHitsSpreadBeyondTheWindow_DoNotSound()
    {
        WallCrashAlarmWatcher watcher = NewWatcher();
        Collider wall = NewWall("Pared_Test");
        Assert.IsFalse(watcher.RegisterHit(wall, Vector3.forward, 0f));
        Assert.IsFalse(watcher.RegisterHit(wall, Vector3.forward, 1f));
        Assert.IsFalse(watcher.RegisterHit(wall, Vector3.forward, 20f), "20 s después ya no es una ráfaga");
        Object.DestroyImmediate(watcher.gameObject);
    }

    [Test]
    public void AfterTheBurst_ThreeMoreHitsSoundAgain()
    {
        var root = new GameObject("Audio_S6-07_Test");
        var audio = root.AddComponent<CabinAudioController>();
        EnsureAwake(audio);
        AssignClip(audio, LoadDesignClip());
        WallCrashAlarmWatcher watcher = NewWatcher();
        Collider wall = NewWall("Pared_Test");

        for (int i = 0; i < 3; i++) watcher.RegisterHit(wall, Vector3.forward, 10f + i);
        audio.StopAlarm();
        Assert.IsFalse(watcher.RegisterHit(wall, Vector3.forward, 20f), "tras sonar, la cuenta vuelve a cero");
        Assert.IsFalse(watcher.RegisterHit(wall, Vector3.forward, 21f));
        Assert.IsTrue(watcher.RegisterHit(wall, Vector3.forward, 22f), "tres choques más vuelven a avisar");

        Object.DestroyImmediate(watcher.gameObject);
        Object.DestroyImmediate(root);
    }

    [Test]
    public void FloorRampsAndOtherBodies_AreNotWallHits()
    {
        WallCrashAlarmWatcher watcher = NewWatcher();
        Collider floor = NewWall("Suelo_Test");
        Collider monster = new GameObject("Monstruo_Test").AddComponent<BoxCollider>();
        monster.gameObject.AddComponent<Rigidbody>();

        for (int i = 0; i < 3; i++)
        {
            Assert.IsFalse(watcher.RegisterHit(floor, Vector3.up, 10f + i), "el suelo no es una pared");
            Assert.IsFalse(watcher.RegisterHit(monster, Vector3.forward, 10f + i), "el monstruo no es una pared");
        }

        Object.DestroyImmediate(monster.gameObject);
        Object.DestroyImmediate(watcher.gameObject);
    }

    [Test]
    public void DestroyedVehicle_CutsTheAlarm()
    {
        var root = new GameObject("Audio_S6-07_Test");
        var audio = root.AddComponent<CabinAudioController>();
        EnsureAwake(audio);
        AssignClip(audio, LoadDesignClip());
        VehicleTerrainGuard guard = NewGuard();
        var watcherGo = new GameObject("Watcher_S6-07_Test");
        WallCrashAlarmWatcher watcher = watcherGo.AddComponent<WallCrashAlarmWatcher>();
        watcher.Bind(guard);

        audio.PlayAlarm();
        Assert.IsTrue(Voice(audio).isPlaying, "la alarma debía estar sonando");
        guard.Destroy(VehicleDestructionCause.Caida);

        Assert.IsFalse(Voice(audio).isPlaying, "la alarma no puede seguir sobre la destrucción");
        Object.DestroyImmediate(guard.gameObject);
        Object.DestroyImmediate(watcherGo);
        Object.DestroyImmediate(root);
    }

    [Test]
    public void WithoutAudioController_DoesNotThrow()
    {
        ClearSingleton();
        WallCrashAlarmWatcher watcher = NewWatcher();
        Collider wall = NewWall("Pared_Test");

        Assert.DoesNotThrow(() =>
        {
            for (int i = 0; i < 3; i++) watcher.RegisterHit(wall, Vector3.forward, 10f + i);
        }, "sin audio en escena la partida sigue corriendo");

        Object.DestroyImmediate(watcher.gameObject);
    }

    [Test]
    public void SampleScene_HasTheWallCrashWatcherInstalled()
    {
        string scene = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");
        string guid = AssetDatabase.AssetPathToGUID("Assets/Scripts/Audio/WallCrashAlarmWatcher.cs");
        Assert.AreNotEqual(string.Empty, guid);
        Assert.That(scene, Does.Contain("guid: " + guid), "el vigía debe estar en la escena, no solo en las pruebas");
        Assert.That(scene, Does.Contain("hitsToWarn: 3"), "los valores con los que se calibró la HU");
        Assert.That(scene, Does.Contain("burstWindowSeconds: 8"), "ventana de ráfaga");
    }
```

Utilidades nuevas: `NewWall(string)` devuelve el `BoxCollider` de un GameObject nuevo; `NewGuard()` devuelve un `VehicleTerrainGuard` sobre un GameObject con `Rigidbody` (`AddComponent<VehicleTerrainGuard>()` cumple el `RequireComponent`); `NewWatcher()` devuelve un `WallCrashAlarmWatcher` en su propio GameObject.

- [ ] **Step 2: Corre los tests y verifica que fallan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "AlarmAudioTests"`
Expected: FAIL — `WallCrashAlarmWatcher` no existe (CS0246).

- [ ] **Step 3: Implementa el vigía**

`Assets/Scripts/Audio/WallCrashAlarmWatcher.cs`. El algoritmo es la decisión, así que va completo:

```csharp
using UnityEngine;

/// <summary>
/// Alarma por choques repetidos contra la misma pared (S6-07, GDD § 12). Observa las colisiones del
/// vehículo y cuenta los impactos contra el mismo collider dentro de una ventana; al llegar al número
/// configurado suena la alarma del sistema. No cambia las reglas de la guardia de terreno ni el daño:
/// solo escucha la física y llama a <see cref="CabinAudioController.PlayAlarm"/>.
/// </summary>
[DisallowMultipleComponent]
public class WallCrashAlarmWatcher : MonoBehaviour
{
    [Tooltip("Choques contra el mismo collider que disparan la alarma (propuesta de producto: 3).")]
    [SerializeField, Min(1)] private int hitsToWarn = 3;

    [Tooltip("Segundos dentro de los cuales los choques cuentan como una misma ráfaga.")]
    [SerializeField, Min(0.1f)] private float burstWindowSeconds = 8f;

    [Tooltip("Componente vertical de la normal a partir del cual el contacto es suelo o rampa, no pared.")]
    [SerializeField, Range(0f, 1f)] private float minWallNormalY = 0.5f;

    private VehicleTerrainGuard guard;
    private Collider lastWall;
    private float lastHitTime = float.NegativeInfinity;

    /// <summary>Choques consecutivos contra <see cref="lastWall"/> (lectura para pruebas y calibración).</summary>
    public int Streak { get; private set; }

    private void Awake()
    {
        Bind(GetComponent<VehicleTerrainGuard>());
    }

    private void OnDisable()
    {
        Bind(null);
    }

    /// <summary>Engancha (o desengancha con null) el evento de destrucción de la guardia. Idempotente.</summary>
    public void Bind(VehicleTerrainGuard target)
    {
        if (guard != null)
        {
            guard.Destroyed -= OnVehicleDestroyed;
        }

        guard = target;

        if (guard != null)
        {
            guard.Destroyed += OnVehicleDestroyed;
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.contactCount == 0)
        {
            return;
        }

        RegisterHit(collision.collider, collision.GetContact(0).normal, Time.time);
    }

    /// <summary>
    /// Cuenta un choque. Solo cuentan los contactos de pared: colliders estáticos (sin
    /// <see cref="Rigidbody"/>, lo que excluye al monstruo) cuya normal sea casi horizontal (lo que
    /// excluye el suelo y las rampas). Devuelve true si este choque disparó la alarma.
    /// </summary>
    public bool RegisterHit(Collider other, Vector3 contactNormal, float now)
    {
        if (other == null || other.attachedRigidbody != null)
        {
            return false;
        }

        if (Mathf.Abs(contactNormal.normalized.y) >= minWallNormalY)
        {
            return false;
        }

        if (other != lastWall || now - lastHitTime > burstWindowSeconds)
        {
            Streak = 1;
        }
        else
        {
            Streak++;
        }

        lastWall = other;
        lastHitTime = now;

        if (Streak < hitsToWarn)
        {
            return false;
        }

        // Una alarma por ráfaga: la cuenta vuelve a cero y hacen falta tres choques más.
        Streak = 0;
        lastWall = null;

        CabinAudioController audio = CabinAudioController.Instance;
        if (audio != null)
        {
            audio.PlayAlarm();
        }

        return true;
    }

    private void OnVehicleDestroyed(VehicleTerrainGuard _)
    {
        CabinAudioController audio = CabinAudioController.Instance;
        if (audio != null)
        {
            audio.StopAlarm();
        }

        enabled = false;
    }
}
```

- [ ] **Step 4: El instalador añade el vigía al vehículo**

En `AlarmClipInstaller.InstallInScene(Scene scene)`, después de asignar `alarmClip`, añade el componente de forma idempotente al mismo GameObject de la guardia (el que tiene el `Rigidbody` del vehículo), para que las colisiones lleguen a él:

```csharp
VehicleTerrainGuard guard = Object.FindFirstObjectByType<VehicleTerrainGuard>();
if (guard != null && guard.GetComponent<WallCrashAlarmWatcher>() == null)
{
    guard.gameObject.AddComponent<WallCrashAlarmWatcher>();
}
else if (guard == null)
{
    Debug.LogError("[AlarmClipInstaller] No hay VehicleTerrainGuard en la escena: el vigía de choques no se instaló.");
}
```

- [ ] **Step 5: Corre el instalador y verifica el componente en la escena**

```bash
pgrep -fl "Unity.app/Contents/MacOS/Unity"    # esperado: vacío
"/Applications/Unity/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath "$HOME/Rover Dive" \
  -executeMethod AlarmClipInstaller.InstallInSampleScene -quit -logFile "$TMPDIR/s6-07-install.log"
grep -c "$(grep -m1 '^guid:' Assets/Scripts/Audio/WallCrashAlarmWatcher.cs.meta | cut -d' ' -f2)" \
  Assets/Scenes/SampleScene.unity    # esperado: 1 (el script GUID, no el nombre de la clase)
grep -n "hitsToWarn:\|burstWindowSeconds:" Assets/Scenes/SampleScene.unity
```

- [ ] **Step 6: Corre los tests y verifica que pasan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "AlarmAudioTests"`
Expected: PASS (Task 1 + Task 2 + Task 3).

- [ ] **Step 7: Commit**

```bash
git add Assets/Scripts/Audio/WallCrashAlarmWatcher.cs \
        Assets/Scripts/Audio/WallCrashAlarmWatcher.cs.meta \
        Assets/Scripts/Editor/AlarmClipInstaller.cs \
        Assets/Tests/Editor/AlarmAudioTests.cs Assets/Scenes/SampleScene.unity
git commit -m "feat(S6-07): alarma por choques repetidos contra la misma pared"
```

---

### Task 4: Verificación de la rama (suite completa, escena real y escucha)

**Files:**
- Verify: `Assets/Scenes/SampleScene.unity`, `Assets/Audio/SFX/alarm_effect.wav`
- Modify: `docs/audio-levels-reference.md` (solo si la medición final difiere)

**Interfaces:**
- Consumes: todo lo anterior.
- Produces: nada nuevo; la evidencia del cierre.

- [ ] **Step 1: Verifica la escena por GUID, no por nombre de clase**

```bash
cd "$HOME/Rover Dive"
grep -n "alarmClip:" Assets/Scenes/SampleScene.unity
grep -n "alarmVolume:" Assets/Scenes/SampleScene.unity
grep -c "$(grep -m1 '^guid:' Assets/Audio/SFX/alarm_effect.wav.meta | cut -d' ' -f2)" Assets/Scenes/SampleScene.unity
grep -c "$(grep -m1 '^guid:' Assets/Scripts/Audio/WallCrashAlarmWatcher.cs.meta | cut -d' ' -f2)" Assets/Scenes/SampleScene.unity
```
Expected: `alarmClip` con el GUID del `.wav` (no `fileID: 0`), `alarmVolume: 0.85`, y `1` para cada GUID.

- [ ] **Step 2: Corre la suite completa contra la base y compara nombres de fallo, no cuentas**

```bash
pgrep -fl "Unity.app/Contents/MacOS/Unity"    # esperado: vacío
git worktree add /tmp/s607-base 6aa9eae
bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh /tmp/s607-base
bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive"
git worktree remove /tmp/s607-base --force
```

Compara los `test-results.xml` con Python (`{fullname for tc in ET.parse(x).iter('test-case') if tc.get('result') != 'Passed'}`): `rama − base` debe estar **vacío**. Reporta «N fallos de M en la base, los mismos N de M+k aquí» en vez de «la suite tiene N fallos». Restaura el ruido que el batchmode re-serializa (`git checkout --` sobre materiales, prefabs y escenas que la historia no toca) antes de stagear nada.

- [ ] **Step 3: Escucha en Play Mode (la prueba que ningún test cubre)**

Abre `SampleScene`, entra en Play:

1. **Oxígeno:** selecciona `Rover_Vehicle`, en el Inspector pon `consecutiveIncrements` en 8 y `secondsToNextIncrement` en 1. A la novena subida debe sonar la alarma del diseño una vez, más fuerte que el motor y la cabina, y cortarse sola a los ~4.25 s. Deja que el oxígeno llegue a 0: la alarma se corta y se oye el golpe de muerte.
2. **Pared:** choca tres veces contra la misma roca o pared dentro de 8 s; la alarma suena en el tercero. Choca una vez, espera, y choca contra otra pared: no suena. Provoca una caída por barranco con la alarma sonando: se corta.

Si nadie lo escuchó, dilo como pendiente en el reporte en vez de dar la HU por verificada solo con EditMode.

- [ ] **Step 4: Reporte del cierre**

Deja constancia de: LUFS medido del clip y resultante, los dos disparadores, los valores ratificados de `hitsToWarn`/`burstWindowSeconds`, el resultado de la comparación de fallos y qué de la escucha quedó pendiente. Lo que quede fuera (música de aviso crítica, mezcla final, la regla que mata por choques repetidos) va como hallazgo al PM, no se implementa aquí.