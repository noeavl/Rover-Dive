# S6-08 — La respiración del oxígeno crítico: la asfixia se escucha

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que el estado crítico del oxígeno (por debajo del 20 %) suene con el clip de respiración del diseño, sostenido en bucle mientras dure el estado y cortado al salir, por debajo de la alarma y por encima del ambiente y del motor.

**Architecture:** El enganche ya existe: `VehicleOxygenController.UpdateCriticalState()` llama a `CabinAudioController.SetCriticalBreathing(bool)` en cada flanco del umbral, sobre una fuente dedicada en bucle. Esta HU no añade mecánica: sustituye el clip provisional sintetizado de S4-03 por el clip del diseño mediante un instalador de escena re-ejecutable, deja el volumen de la respiración en 0.70 (banda de efectos, debajo de la alarma a 0.85) y fija con pruebas EditMode el cableado y los cuatro escenarios. No se toca el consumo, el umbral ni la restauración del oxígeno.

**Tech Stack:** Unity 6000.0.83f1, C#, `AudioSource` / `AudioMixerGroup` (grupo `SFX` de `RoverAudioMixer.mixer`), NUnit EditMode, ffmpeg `loudnorm`.

**Spec:** `~/Documents/rover-dive/user-stories/s6.md` § S6-08; GDD 16.8.1 (Tanque de Oxígeno) y GDD § 12 «Falta de Oxígeno (Estado Crítico)».

## Global Constraints

- Épica M-05; Sprint S6 (colchón 30/11–04/12); **1 SP**; asignado Noé; revisor Tobias. Rama `feature/S6-08-respiracion-oxigeno-critico` (base `main`).
- **Máximo 2 SP por HU** (SCRUM.md). Esta HU es 1 SP: no crece.
- **La HU es autosuficiente**: los IDs de otras HUs solo viven en `Bloqueada por`, `Desbloquea a` y `Alcance (Fuera)`; nunca en el cuerpo.
- **Regla 1 (negocio):** el clip es el del diseño y suena mientras el oxígeno esté por debajo del umbral crítico.
- **Regla 2:** es un efecto sostenido, no un aviso puntual → `loop = true` mientras dure el estado.
- **Regla 3:** volumen por debajo de la alarma (0.85) y por encima del ambiente (0.45) y del motor (0.60).
- **Regla 4:** esta HU **no cambia** el consumo, el umbral ni la restauración del oxígeno; solo le pone sonido al estado crítico.
- **Clip de origen:** `~/Downloads/breath_effect.mp3`, 8.42 s, 2 canales, 16 kHz. Destino: `Assets/Audio/SFX/breathing_effect.wav`, **mono, PCM 16-bit, 44.1 kHz**, normalizado a **−23.0 LUFS / pico −5.4 dBFS** con `loudnorm` en dos pasadas (medido: −23.01 LUFS, TP −5.36, DC −0.000012, sin muestras planas).
- **Empalme del bucle verificado:** el salto entre el último y el primer sample del archivo mono es 13/32768 (≈ −68 dBFS); no requiere recorte ni crossfade.
- **Volumen en la fuente:** `breathingVolume = 0.70`, ya serializado en `SampleScene` y como valor por defecto del controlador. Resultante con el master a −3 dB: −23.0 + 20·log10(0.70) − 3 ≈ **−29.1 LUFS** (banda de efectos, ~9 dB sobre el ambiente resultante).
- **Instalador re-ejecutable, nunca YAML a mano.** `.meta` obligatorio en todo archivo nuevo (`.cs`, `.wav`); `git status` limpio antes de stagear.
- **Pruebas por cableado, no por audio audible** (en batchmode no hay dispositivo de salida): qué fuente, qué clip, `loop`, volumen relativo y grupo del mixer.
- **No retocar clips de otras HUs.** Si aparece un clip ajeno mal nivelado, es un hallazgo para el PM, no una edición silenciosa.

## Review Focus

Cinco clases de entrada/fallo que la historia implica y que ningún test cubre hoy; cada una se ancla a la tarea que posee el código.

1. **El umbral se cruza sin `CabinAudioController` en escena** (arranque, pruebas, nivel sin audio): no debe lanzar excepción ni dejar la partida sin correr. → Task 2.
2. **Un observador llama `SetCriticalBreathing(true)` cada frame** (el estado se consulta por frame): el bucle no puede rebobinarse a 0 ni chasquear. → Task 2.
3. **El jugador muere con la respiración sonando** (oxígeno a 0): la respiración se corta y no tapa el golpe de muerte. → Task 2.
4. **Re-entrada al estado crítico tras un reinicio/reintento**: una sola voz, sin duplicados ni respiraciones superpuestas. → Task 2.
5. **El instalador no se corrió y `breathingClip` está vacío**: el juego sigue sonando con el provisional sintetizado, no en silencio ni con excepción. → Task 2.

## Decisión explícita (supuestos del spec que no se cumplen)

- El contexto dice «hoy ese aviso no existe», pero **no es cierto**: S4-03 dejó `UpdateCriticalState()` → `SetCriticalBreathing(bool)` y un clip provisional sintetizado (`OxygenAudioPlaceholders.Breathing`). Esta HU **no inventa un enganche nuevo**: reemplaza el provisional por el clip del diseño, ajusta el balance y fija el comportamiento con pruebas.
- El Escenario 3 («recuperando oxígeno por encima del umbral») **no ocurre en la partida**: el GDD 16.8.1 dice «El Oxígeno no recupera la cantidad ya consumida» (`concept-definition.md:535`). El flanco de salida ya está implementado de forma simétrica y se prueba; en juego se alcanza al morir o al reiniciar la escena (recarga completa). No se toca el oxígeno (Regla 4).
- La música de aviso crítico aún no existe (su HU es hermana). El Escenario 4 se ancla por ahora al **orden de volúmenes** contra la alarma (0.85) y se re-medirá en la mezcla final del juego.

---

### Task 1: El clip del diseño + instalador de escena

**Files:**
- Create: `Assets/Audio/SFX/breathing_effect.wav` (+ `.meta`)
- Create: `Assets/Scripts/Editor/OxygenBreathingInstaller.cs` (+ `.meta`)
- Create: `Assets/Tests/Editor/OxygenBreathingAudioTests.cs` (+ `.meta`)
- Modify: `docs/audio-levels-reference.md` (fila de la tabla + nota S6-08)

**Interfaces:**
- Consumes: nada previo (primera tarea).
- Produces: `OxygenBreathingInstaller.ClipPath` (const `string` = `"Assets/Audio/SFX/breathing_effect.wav"`); `public static void ConfigureClip()`; `public static void InstallInSampleScene()`; `public static CabinAudioController InstallInScene(Scene scene)`.

- [ ] **Step 1: Escribe los tests que fallan (clip, importación, asignación en escena)**

```csharp
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>S6-08 — La respiración del oxígeno crítico: clip del diseño, instalador y enganche al umbral.</summary>
public class OxygenBreathingAudioTests
{
    // ── Task 1: clip e instalador ─────────────────────────────────────────

    [Test]
    public void DesignClip_ExistsAsMonoPcmAudio44k()
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(OxygenBreathingInstaller.ClipPath);
        Assert.IsNotNull(clip, "Falta " + OxygenBreathingInstaller.ClipPath);
        Assert.AreEqual(1, clip.channels, "mono");
        Assert.AreEqual(44100, clip.frequency, "44.1 kHz");
        Assert.Greater(clip.length, 8f, "la respiración del diseño dura 8.3 s, no es un tick");
        Assert.Less(clip.length, 9f, "no es una cama de minutos: es el jadeo del estado crítico");
    }

    [Test]
    public void DesignClip_IsNormalizedBelowFullScale()
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(OxygenBreathingInstaller.ClipPath);
        var data = new float[clip.samples];
        Assert.IsTrue(clip.GetData(data, 0), "no se pudo leer el clip");

        float peak = 0f;
        for (int i = 0; i < data.Length; i++)
            peak = Mathf.Max(peak, Mathf.Abs(data[i]));

        Assert.Less(peak, 0.9f, "el pico debe quedar por debajo de −1 dBFS");
    }

    [Test]
    public void ConfigureClip_LeavesTheImporterAsLoopReadySfx()
    {
        OxygenBreathingInstaller.ConfigureClip();   // idempotente: reescribe los mismos valores

        AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(OxygenBreathingInstaller.ClipPath);
        Assert.IsNotNull(importer, "el clip debe existir");
        AudioImporterSampleSettings s = importer.defaultSampleSettings;
        Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, s.loadType);
        Assert.AreEqual(AudioCompressionFormat.PCM, s.compressionFormat);
        Assert.AreEqual(AudioSampleRateSetting.OverrideSampleRate, s.sampleRateSetting);
        Assert.AreEqual(44100, s.sampleRateOverride);
        Assert.IsTrue(s.preloadAudioData);
        Assert.IsTrue(importer.forceToMono);
        Assert.IsFalse(importer.loadInBackground);
    }

    [Test]
    public void SampleScene_HasTheBreathingClipAssignedToTheAudioManager()
    {
        string sceneYaml = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");
        string guid = AssetDatabase.AssetPathToGUID(OxygenBreathingInstaller.ClipPath);
        Assert.AreNotEqual(string.Empty, guid, OxygenBreathingInstaller.ClipPath);
        Assert.That(sceneYaml, Does.Contain("breathingClip: {fileID: 8300000, guid: " + guid),
            "breathingClip sin asignar en CabinAudioController");
    }
}
```

- [ ] **Step 2: Corre el test y verifica que falla**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "OxygenBreathingAudioTests"`
Expected: FAIL — `OxygenBreathingInstaller` no existe (error de compilación).

- [ ] **Step 3: Importa y normaliza el clip**

Convierte primero a mono 44.1 kHz y **mide ese archivo** (el downmix cambia el loudness):

```bash
FF=~/.hermes/tools/ffmpeg-9.0.1-darwin-arm64/ffmpeg
"$FF" -y -hide_banner -i ~/Downloads/breath_effect.mp3 -ac 1 -ar 44100 -c:a pcm_s16le "$TMPDIR/s608_raw.wav"
"$FF" -hide_banner -nostats -i "$TMPDIR/s608_raw.wav" \
  -af loudnorm=I=-23:TP=-1:print_format=json -f null -
# esperado: input_i −19.74 · input_tp −2.10 · input_lra 2.90 · input_thresh −37.08 · target_offset −5.33
```

Segunda pasada con esos valores y `linear=true` (ganancia, sin dinámica):

```bash
"$FF" -y -hide_banner -i "$TMPDIR/s608_raw.wav" \
  -af "loudnorm=I=-23:TP=-1:LRA=11:measured_I=-19.74:measured_TP=-2.10:measured_LRA=2.90:measured_thresh=-37.08:offset=-5.33:linear=true" \
  -ar 44100 -ac 1 -c:a pcm_s16le "Assets/Audio/SFX/breathing_effect.wav"
"$FF" -hide_banner -nostats -i "Assets/Audio/SFX/breathing_effect.wav" \
  -af loudnorm=I=-23:TP=-1:print_format=json -f null - 2>&1 | grep input_i
# esperado: input_i ≈ −23.0
```

Si el paso 1 imprime otros números (otra versión de ffmpeg), usa **esos** en `measured_*`; el resultado esperado sigue siendo −23.0 ±0.2 LUFS.

- [ ] **Step 4: Implementa el instalador**

`OxygenBreathingInstaller` sigue el patrón exacto de `RadarSoundInstaller`:
`ConfigureClip()` idempotente con `AssetImporter.GetAtPath`, `loadType = DecompressOnLoad`, `compressionFormat = PCM`, `sampleRateSetting = OverrideSampleRate`, `sampleRateOverride = 44100`, `preloadAudioData = true` (**dentro de `defaultSampleSettings`**, no en `AudioImporter`: en Unity 6 la propiedad vieja es CS0619 y tumba la compilación), `forceToMono = true`, `loadInBackground = false`, `SaveAndReimport()`; `InstallInScene(Scene)` con `FindFirstObjectByType<CabinAudioController>()`, asigna `breathingClip` por `SerializedObject` (si la propiedad o el controlador no existen, `Debug.LogError` y `null`), `ApplyModifiedProperties()` + `EditorUtility.SetDirty`; `InstallInSampleScene()` abre `Assets/Scenes/SampleScene.unity`, llama `InstallInScene`, `MarkSceneDirty` + `SaveScene`. Añade `[MenuItem("Tools/Rover-Dive/Audio/Instalar respiración del oxígeno crítico en SampleScene")]` y también `[MenuItem("Tools/Rover-Dive/Audio/Importar respiración del oxígeno crítico")]` para `ConfigureClip`.

- [ ] **Step 5: Corre el instalador y verifica la asignación**

En batchmode (cierra el editor si está abierto: mantiene el lock del proyecto):

```bash
pgrep -fl "Unity.app/Contents/MacOS/Unity"    # esperado: vacío
"/Applications/Unity/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath "$HOME/Rover Dive" \
  -executeMethod OxygenBreathingInstaller.InstallInSampleScene -quit -logFile "$TMPDIR/s6-08-install.log"
grep -n "breathingClip:" "Assets/Scenes/SampleScene.unity"   # esperado: guid del .wav, no fileID: 0
```

- [ ] **Step 6: Corre el test y verifica que pasa; documenta la medición**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "OxygenBreathingAudioTests"`
Expected: PASS (los cuatro tests de Task 1).

En `docs/audio-levels-reference.md`, añade a la tabla:

```markdown
| `Assets/Audio/SFX/breathing_effect.wav` | −23.0 | −5.4 | 0.70 | SFX | −29.1 LUFS |
```

y una nota «Respiración del oxígeno crítico (S6-08)»: clip mono 44.1 kHz de 8.33 s, bucle con empalme de −68 dBFS, normalizado en dos pasadas a −23 LUFS, volumen 0.70 → −29.1 LUFS resultante; por encima del ambiente (−38.9) y del motor (−38.9) y por debajo de la alarma (0.85). Actualiza la lista de «Pendiente para la mezcla final» para que ya no incluya la respiración entre los sonidos sintetizados.

- [ ] **Step 7: Commit**

```bash
git add Assets/Audio/SFX/breathing_effect.wav Assets/Audio/SFX/breathing_effect.wav.meta \
        Assets/Scripts/Editor/OxygenBreathingInstaller.cs Assets/Scripts/Editor/OxygenBreathingInstaller.cs.meta \
        Assets/Tests/Editor/OxygenBreathingAudioTests.cs Assets/Tests/Editor/OxygenBreathingAudioTests.cs.meta \
        Assets/Scenes/SampleScene.unity docs/audio-levels-reference.md
git commit -m "feat(S6-08): clip de respiración crítica + instalador de escena"
```

---

### Task 2: El enganche al umbral, fijado con pruebas

**Files:**
- Modify: `Assets/Scripts/Audio/CabinAudioController.cs` (propiedad pública de volumen)
- Modify: `Assets/Scripts/Audio/OxygenAudioPlaceholders.cs` (docstrings: ya no es el clip por defecto)
- Test: `Assets/Tests/Editor/OxygenBreathingAudioTests.cs`

**Interfaces:**
- Consumes: `CabinAudioController.SetCriticalBreathing(bool)` (ya existe), `breathingClip`, `breathingSource`, `breathingVolume`, `sfxGroup`; `VehicleOxygenController.Tick(float)`, `.Config` (`VehicleStorageConfig`), `.Initialize()`, `.RandomRange`; `CabinAudioController.Instance` (fijado en `Awake`).
- Produces: `public float BreathingVolume => breathingVolume;` (0.70). Sin cambios de comportamiento: el enganche ya está en `UpdateCriticalState()`.

- [ ] **Step 1: Escribe los tests que fallan (entrada, sostenimiento, salida, banda, ruteo, degradación, muerte)**

Añade al mismo archivo, antes de la llave final:

```csharp
    // ── Task 2: el estado crítico y su respiración ───────────────────────

    [Test]
    public void CrossingTheThreshold_PlaysTheDesignClipInLoop()
    {
        var root = new GameObject("Audio_S6-08_Test");
        var audio = root.AddComponent<CabinAudioController>();
        AssignClip(audio, LoadDesignClip());
        VehicleOxygenController oxygen = NewOxygen();   // 1000 u, umbral 200 u

        oxygen.Tick(1601f);                              // 199.5 u: cruza el umbral

        AudioSource voice = Voice(audio);
        Assert.IsNotNull(voice, "cruzar el umbral debe prender la respiración");
        Assert.AreEqual(LoadDesignClip(), voice.clip, "debe sonar el clip del diseño");
        Assert.IsTrue(voice.loop, "es un estado sostenido, no un aviso puntual");
        Assert.AreEqual(audio.BreathingVolume, voice.volume, 1e-3f);

        Object.DestroyImmediate(oxygen.gameObject);
        Object.DestroyImmediate(root);
    }

    [Test]
    public void ActiveTwiceWhilePlaying_DoesNotRestartTheLoop()
    {
        var root = new GameObject("Audio_S6-08_Test");
        var audio = root.AddComponent<CabinAudioController>();
        AssignClip(audio, LoadDesignClip());

        audio.SetCriticalBreathing(true);
        AudioSource voice = Voice(audio);
        voice.time = 1f;                    // semilla: en batchmode el reloj de audio no avanza
        float before = voice.time;

        audio.SetCriticalBreathing(true);   // un observador que consulta el estado cada frame
        Assert.AreEqual(before, voice.time, 1e-3f,
            "repetir SetCriticalBreathing(true) no debe rebobinar el bucle (stutter 60×/s)");

        Object.DestroyImmediate(root);
    }

    [Test]
    public void LeavingTheCriticalState_StopsTheBreathing()
    {
        var root = new GameObject("Audio_S6-08_Test");
        var audio = root.AddComponent<CabinAudioController>();
        AssignClip(audio, LoadDesignClip());

        audio.SetCriticalBreathing(true);
        audio.SetCriticalBreathing(false);

        Assert.IsFalse(Voice(audio).isPlaying, "al terminar el estado la respiración se corta");
        Object.DestroyImmediate(root);
    }

    [Test]
    public void ReenteringTheCriticalState_ReusesOneVoice_AndNeverStacks()
    {
        var root = new GameObject("Audio_S6-08_Test");
        var audio = root.AddComponent<CabinAudioController>();
        AssignClip(audio, LoadDesignClip());

        audio.SetCriticalBreathing(true);
        AudioSource first = Voice(audio);
        audio.SetCriticalBreathing(false);
        audio.SetCriticalBreathing(true);   // reintento / re-entrada rápida al estado

        Assert.AreSame(first, Voice(audio), "una sola voz en serie");
        Assert.AreEqual(1, CountSourcesUsing(audio, LoadDesignClip()), "no se encima otra voz");
        Object.DestroyImmediate(root);
    }

    [Test]
    public void DeathAtZero_CutsTheBreathingBeforeTheDeathHit()
    {
        var root = new GameObject("Audio_S6-08_Test");
        var audio = root.AddComponent<CabinAudioController>();
        AssignClip(audio, LoadDesignClip());
        VehicleOxygenController oxygen = NewOxygen();

        oxygen.Tick(1601f);   // entra en crítico y suena
        oxygen.Tick(400f);    // 199.5 → 0: muere

        Assert.AreEqual(0f, oxygen.CurrentOxygen, 1e-3f);
        Assert.IsFalse(Voice(audio).isPlaying, "la respiración no debe seguir sonando sobre la muerte");

        Object.DestroyImmediate(oxygen.gameObject);
        Object.DestroyImmediate(root);
    }

    [Test]
    public void WithoutTheDesignClip_FallsBackToThePlaceholder()
    {
        var root = new GameObject("Audio_S6-08_Test");
        var audio = root.AddComponent<CabinAudioController>();

        Assert.DoesNotThrow(() => audio.SetCriticalBreathing(true));
        AudioSource voice = Voice(audio);
        Assert.IsNotNull(voice.clip, "sin clip instalado sigue sonando el provisional, no silencio");

        Object.DestroyImmediate(root);
    }

    [Test]
    public void ThresholdCrossed_WithoutAudioController_DoesNotThrow()
    {
        if (CabinAudioController.Instance != null)
            Object.DestroyImmediate(CabinAudioController.Instance.gameObject);

        VehicleOxygenController oxygen = NewOxygen();
        Assert.DoesNotThrow(() => oxygen.Tick(1601f), "sin audio en escena la partida sigue corriendo");

        Object.DestroyImmediate(oxygen.gameObject);
    }

    [Test]
    public void Volumes_BreathingBelowTheAlarmAndAboveAmbientAndEngine()
    {
        var root = new GameObject("Audio_S6-08_Test");
        var audio = root.AddComponent<CabinAudioController>();

        Assert.AreEqual(0.70f, audio.BreathingVolume, 1e-3f);
        Assert.Greater(audio.BreathingVolume, audio.AmbientVolume, "por encima del ambiente");
        Assert.Greater(audio.BreathingVolume, audio.EngineVolume, "por encima del motor");
        Assert.Less(audio.BreathingVolume, ReadVolume(audio, "alarmVolume"), "por debajo de la alarma");
        Assert.Less(audio.BreathingVolume, ReadVolume(audio, "deathVolume"), "por debajo de la muerte");

        Object.DestroyImmediate(root);
    }

    [Test]
    public void BreathingSource_RoutesToTheSfxGroup_LikeTheRestOfTheInterface()
    {
        var root = new GameObject("Audio_S6-08_Test");
        var audio = root.AddComponent<CabinAudioController>();
        AssignClip(audio, LoadDesignClip());

        // El grupo SFX real: sin él la aserción sería null == null y no probaría nada.
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Scripts/Audio/RoverAudioMixer.mixer");
        Assert.IsNotNull(mixer, "falta el mixer del proyecto");
        AudioMixerGroup[] groups = mixer.FindMatchingGroups("SFX");
        Assert.Greater(groups.Length, 0, "el mixer debe tener un grupo SFX");
        AssignSfxGroup(audio, groups[0]);

        audio.SetCriticalBreathing(true);
        AudioSource voice = Voice(audio);
        Assert.AreEqual(groups[0], voice.outputAudioMixerGroup, "la respiración debe ir al grupo SFX");
        Assert.AreEqual(0f, voice.spatialBlend, 1e-3f, "es un sonido de cabina, no del mundo");

        Object.DestroyImmediate(root);
    }

    // ── Utilidades ────────────────────────────────────────────────────────

    /// <summary>Aísla las pruebas: un fallo no debe dejar un `Instance` viejo que haga destruir el siguiente controlador.</summary>
    [TearDown]
    public void TearDown()
    {
        if (CabinAudioController.Instance != null)
            Object.DestroyImmediate(CabinAudioController.Instance.gameObject);
    }

    private static AudioClip LoadDesignClip() =>
        AssetDatabase.LoadAssetAtPath<AudioClip>(OxygenBreathingInstaller.ClipPath);

    /// <summary>Tanque de 1000 u con umbral en 200 u y sin incrementos: 1601 s lo dejan en 199.5 u.</summary>
    private static VehicleOxygenController NewOxygen()
    {
        var go = new GameObject("Oxygen_S6-08_Test");
        var oxygen = go.AddComponent<VehicleOxygenController>();
        VehicleStorageConfig config = VehicleStorageConfig.CreateDefault();
        config.oxygenCapacity = 1000f;
        config.oxygenIncrementMinSeconds = 100000f;
        config.oxygenIncrementMaxSeconds = 100000f;
        oxygen.Config = config;
        oxygen.RandomRange = (min, max) => 100000f;
        oxygen.Initialize();
        return oxygen;
    }

    private static void AssignClip(CabinAudioController controller, AudioClip clip)
    {
        var serialized = new SerializedObject(controller);
        serialized.FindProperty("breathingClip").objectReferenceValue = clip;
        serialized.ApplyModifiedProperties();
    }

    private static void AssignSfxGroup(CabinAudioController controller, AudioMixerGroup group)
    {
        var serialized = new SerializedObject(controller);
        serialized.FindProperty("sfxGroup").objectReferenceValue = group;
        serialized.ApplyModifiedProperties();
    }

    private static AudioSource Voice(CabinAudioController controller) =>
        (AudioSource)typeof(CabinAudioController)
            .GetField("breathingSource", System.Reflection.BindingFlags.Instance |
                                         System.Reflection.BindingFlags.NonPublic)
            .GetValue(controller);

    private static float ReadVolume(CabinAudioController controller, string field) =>
        (float)typeof(CabinAudioController)
            .GetField(field, System.Reflection.BindingFlags.Instance |
                              System.Reflection.BindingFlags.NonPublic)
            .GetValue(controller);

    private static int CountSourcesUsing(CabinAudioController controller, AudioClip clip)
    {
        int count = 0;
        foreach (AudioSource source in controller.GetComponents<AudioSource>())
            if (source.clip == clip) count++;
        return count;
    }
```

Añade al inicio del archivo `using UnityEngine.Audio;` y `using Object = UnityEngine.Object;`.

- [ ] **Step 2: Corre el test y verifica que falla**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "OxygenBreathingAudioTests"`
Expected: FAIL — `CabinAudioController` no declara `BreathingVolume` (error de compilación).

- [ ] **Step 3: Expón el volumen y corrige los docstrings**

En `CabinAudioController`, junto a las demás propiedades públicas de volumen (después de `AmbientVolume` / `EngineVolume`):

```csharp
/// <summary>Volumen de la respiración del estado crítico (S6-08): por debajo de la alarma y por encima del ambiente y del motor.</summary>
public float BreathingVolume => breathingVolume;
```

En `OxygenAudioPlaceholders`, actualiza los docstrings de la clase y de `Breathing` para decir que la respiración **ya no** es el clip por defecto: solo suena si `breathingClip` no está asignado en el controlador. No cambies la síntesis ni los demás sonidos.

El guard de idempotencia en `SetCriticalBreathing` ya existe (`if (!breathingSource.isPlaying) breathingSource.Play();` y `Stop()` solo en el flanco de salida). No lo reescribas; si `ActiveTwiceWhilePlaying_DoesNotRestartTheLoop` falla, es que el guard se perdió: reponlo con esa forma. No añadas fades ni cambios de clip que la historia no pide (Regla 2: el corte al salir es seco, como el fin del estado).

- [ ] **Step 4: Corre el test y verifica que pasa**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "OxygenBreathingAudioTests"`
Expected: PASS (los 13 tests del archivo).

- [ ] **Step 5: Verifica en Play Mode (los cuatro escenarios)**

Abre el editor, entra en Play y selecciona `Rover_Vehicle` (el GameObject con `VehicleOxygenController`):

1. En «Telemetría», pon `Current Oxygen = 295`: el nivel cruza el umbral de 300 u y **suena el jadeo** (Escenario 1).
2. Déjalo correr: la respiración **se sostiene** sin reiniciarse ni chasquear, por encima del ambiente y el motor (Escenario 2).
3. Pon `Current Oxygen = 400`: en el siguiente frame el estado deja de ser crítico y **la respiración se corta**, vuelve el ambiente (Escenario 3, alcanzable solo por inspección porque el oxígeno no se recupera en juego).
4. Con el estado crítico, pulsa la tecla 8 para activar los logs y comprueba que la alarma y la respiración conviven: la alarma (0.85) por encima del jadeo (0.70), y ambos por encima del ambiente y el motor (Escenario 4).

Pon `Current Oxygen = 0` al final: la respiración se corta y suena el golpe de muerte.

- [ ] **Step 6: Commit**

```bash
# Cualquier corrida batchmode reescribe .mat/.prefab/.unity que no tocó. Revisa `git status --short`
# y restaura SOLO esos archivos ajenos (git checkout -- <ruta exacta>); nunca los de esta HU.
git add Assets/Scripts/Audio/CabinAudioController.cs Assets/Scripts/Audio/OxygenAudioPlaceholders.cs \
        Assets/Tests/Editor/OxygenBreathingAudioTests.cs
git commit -m "test(S6-08): enganche de la respiración al umbral crítico, probado y balanceado"
```

---

## Verificación final

```bash
bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "OxygenBreathingAudioTests|VehicleOxygenControllerTests|MonsterCabinAudioTests|InterferenceStaticTests"
```

Expected: PASS los cuatro archivos, `total = base + 13`. Antes de atribuir un fallo a esta HU, córrelo también sobre el merge-base en un worktree desechable y compara **nombres** de fallos, no conteos.