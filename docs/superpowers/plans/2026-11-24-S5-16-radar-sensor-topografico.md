# S5-16 — El radar del sensor topográfico — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que el sensor topográfico lateral suene un radar del diseño en el instante exacto en que el jugador resuelve el patrón de puntos, una sola vez y por encima del ambiente y del motor.

**Architecture:** El enganche vive en `SensorScreen.HandleMinigameSolved`, que ya es «el jugador resolvió el minijuego de esta pantalla»: se filtra a `SensorType.Izquierdo` y se llama a `CabinAudioController.PlayRadar()`. El controlador es el único dueño del audio: un `AudioClip` nuevo, un `radarVolume` de interfaz (0.7, por debajo de la alarma 0.85 y la muerte 1.0) y una `AudioSource` dedicada que se crea en runtime, igual que el zumbido fluorescente de S5-17 — así el radar no se encima consigo mismo ni se corta con `PlayOneShot`, y no hay que editar el YAML de la escena. El clip del diseño se importa mono/44.1 kHz/PCM 16-bit y se normaliza a −20.4 LUFS, porque llega a −0.0 dBTP y a −9.95 LUFS: al mismo fader que los demás efectos de interfaz taparía todo.

**Tech Stack:** Unity 6 (6000.0.83f1) · C# · NUnit (EditMode) · `AudioSource`/`AudioMixerGroup` · ffmpeg para convertir y medir el clip · `unity` CLI 1.0.0 para la suite.

**Spec:** HU S5-16 (Épica M-05) en `~/Documents/rover-dive/user-stories/s5.md`; GDD Sección 12 citado en `~/Documents/rover-dive/concept-definition.md:847` («Sensor Topográfico (Lateral)»). Rama `feature/S5-16-radar-sensor-topografico`, base `main`.

## Global Constraints

- Unity 6000.0.83f1. No se agregan paquetes ni se toca `Packages/manifest.json`.
- El clip es el del diseño (`~/Downloads/ping_effect.wav`, 5.00 s), convertido a **mono, 44.1 kHz, PCM de 16 bits**, importado con `loadType = DecompressOnLoad`, `compressionFormat = PCM`, `sampleRateOverride = 44100`, `preloadAudioData = true`, `forceToMono = true`. No se recorta, ni se acelera, ni se le cambia el tono.
- Volumen `radarVolume = 0.7`: por encima del ambiente (`ambientVolume` 0.35), la cabina (0.45) y el motor (0.5); por debajo de la alarma de oxígeno (`alarmVolume` 0.85) y de la muerte (`deathVolume` 1.0). Es el mismo valor que `uiVolume`: el radar es un efecto de interfaz, no un aviso crítico.
- **Nunca en bucle** (`loop = false`) y **una sola voz**: una `AudioSource` dedicada, no `PlayOneShot` sobre la fuente compartida. Resolver dos veces seguidas reinicia la voz, no la duplica.
- **Esta HU no cambia el trazado, la duración ni las reglas del sensor topográfico.** No se toca `LeftSensorMinigame`, `PatternLock` ni `LeftSensorScreenView`: el enganche es un observador del evento `Solved` que ya existía.
- No se toca el audio de otras pantallas (flotante, estática, panel), ni los cuatro avisos de los minijuegos, ni la mezcla final.
- Todo lo que llega a `SampleScene` entra por un `[MenuItem]` re-ejecutable, nunca editando el YAML a mano (misma razón que `FluorescentLightInstaller`).
- El Editor debe estar **cerrado** para la suite. El CLI instalado es `unity` 1.0.0: el comando es `unity test --mode EditMode`.

## Decisiones de producto

| Pregunta | Decisión |
|---|---|
| ¿Dónde se engancha? | En `SensorScreen.HandleMinigameSolved`, filtrando `SensorType.Izquierdo`. Es el único punto que ya significa «el jugador resolvió el patrón de esta pantalla», y no obliga a tocar el minijuego (Regla 4). |
| ¿Por qué solo el Izquierdo? | El GDD escribe «Sensor izquierdo/derecho», pero el Sensor Derecho no entra en esta versión (W-09, `concept-definition.md:216`) y su pantalla es «SIN SEÑAL». El topográfico que el jugador resuelve es el lateral izquierdo. |
| ¿Fuente propia o `PlaySFX`? | Fuente propia. `PlayOneShot` mezcla voces y no se puede cortar: dos resoluciones seguidas solaparían dos radares de 5 s. Con fuente propia, la segunda reinicia la primera. |
| ¿Dónde vive el clip? | `Assets/Audio/UI/radar.wav`. Es 2D (`spatialBlend = 0`), como los cuatro avisos de S5-20, no un loop 3D de `Assets/Audio/SFX/`. |
| ¿Normalizar el clip? | Sí. Llega a −9.95 LUFS / −0.0 dBTP; al 0.7 de fader quedaría ~10 dB por encima de los demás efectos de interfaz y con riesgo de saturar. Se normaliza a −20.4 LUFS / −1.5 dBTP, el mismo criterio ASWG/ITU que S5-17. |

## Review Focus

1. **El radar suena en la pantalla equivocada.** Resolver el patrón del Sensor Frente o del Trasero no debe dispararlo: el filtro es de una línea y es lo más fácil de omitir. Test: `SolvingTheFrontPattern_StaysSilent`.
2. **Cancelar a medias dispara el radar.** Salir de la pantalla con el trazo a medias hace `Abort()`, no `Solved`: no debe sonar nada. Test: `CancellingThePattern_PlaysNoRadar`.
3. **Dos resoluciones seguidas enciman dos radares de 5 s.** Debe reiniciarse la misma voz, no crearse otra. Test: `SolvingTwice_ReusesOneVoice`.
4. **El clip saturaba y tapaba la mezcla.** El diseño llega a −0.0 dBTP y −9.95 LUFS; sin normalizar, al 0.7 de fader el radar quedaría ~10 dB sobre el resto. Test: `DesignClip_IsNormalizedBelowFullScale`.
5. **Sin `CabinAudioController` en escena** (tests, cabina de pruebas): resolver el patrón no debe lanzar. Test: `WithoutAnAudioController_SolvingStillWorks`.

---

## File Structure

```
Assets/Audio/UI/radar.wav                       (nuevo: clip del diseño, normalizado)
Assets/Scripts/Editor/RadarSoundInstaller.cs    (nuevo: [MenuItem] importación + [MenuItem] escena)
Assets/Scripts/Audio/CabinAudioController.cs    (modifica: radarClip, radarVolume, radarSource, PlayRadar)
Assets/Scripts/Sensors/SensorScreen.cs          (modifica: disparo al resolver la pantalla lateral)
Assets/Tests/Editor/RadarSoundTests.cs          (nuevo: clip, volumen, enganche, escena)
Assets/Scenes/SampleScene.unity                 (vía instalador: radarClip en AudioManager)
```

---

## Task 1: El clip del diseño, importado como interfaz

**Files:**
- Create: `Assets/Audio/UI/radar.wav` (+ `.meta` de Unity)
- Create: `Assets/Scripts/Editor/RadarSoundInstaller.cs`
- Test: `Assets/Tests/Editor/RadarSoundTests.cs`

**Interfaces:**
- Consumes: `~/Downloads/ping_effect.wav` (5.00 s, 44.1 kHz, estéreo, 16-bit, −9.95 LUFS / −0.0 dBTP).
- Produces: `RadarSoundInstaller.ClipPath` — `const string` = `"Assets/Audio/UI/radar.wav"`; `RadarSoundInstaller.ConfigureClip()` — `void` idempotente; `RadarSoundTests` — clase de test.

- [ ] **Step 1: Copiar y normalizar el clip**

  ```bash
  cd "/Users/noeabelvargaslopez/Rover Dive" && mkdir -p Assets/Audio/UI
  FF=~/.hermes/tools/ffmpeg-9.0.1-darwin-arm64/ffmpeg
  SCRATCH=~/.hermes/cache/scratch
  # 1) mono 44.1 kHz PCM 16-bit
  $FF -y -v error -i ~/Downloads/ping_effect.wav -ac 1 -ar 44100 -c:a pcm_s16le "$SCRATCH/radar_mono.wav"
  # 2) medir (loudnorm ITU-R BS.1770 / EBU R128)
  $FF -hide_banner -nostats -i "$SCRATCH/radar_mono.wav" \
    -af loudnorm=I=-20.4:TP=-1.5:print_format=json -f null -
  ```

  Esperado en el paso 2: `input_i "-12.95"`, `input_tp "-0.00"`, `input_lra "0.00"`, `input_thresh "-25.27"`, `target_offset "-1.41"`.

  ```bash
  # 3) normalizar con esos valores medidos (linear=true: solo gain, sin dinámica)
  $FF -y -v error -i "$SCRATCH/radar_mono.wav" \
    -af "loudnorm=I=-20.4:TP=-1.5:LRA=11:measured_I=-12.95:measured_TP=-0.00:measured_LRA=0.00:measured_thresh=-25.27:offset=-1.41:linear=true" \
    -ac 1 -ar 44100 -c:a pcm_s16le Assets/Audio/UI/radar.wav
  # 4) comprobar
  $FF -hide_banner -i Assets/Audio/UI/radar.wav 2>&1 | grep -E "Duration|Stream"
  $FF -hide_banner -nostats -i Assets/Audio/UI/radar.wav \
    -af loudnorm=I=-20.4:TP=-1.5:print_format=json -f null - 2>&1 | sed -n '/{/,/}/p' | head -4
  ```

  Esperado: `Duration: 00:00:05.00`, `pcm_s16le ... 44100 Hz, mono`; `input_i "-20.88"`, `input_tp "-6.91"`.

- [ ] **Step 2: Escribir los tests que fallan** — `Assets/Tests/Editor/RadarSoundTests.cs`

  ```csharp
  // Assets/Tests/Editor/RadarSoundTests.cs
  using NUnit.Framework;
  using UnityEditor;
  using UnityEngine;

  /// <summary>S5-16 — El radar del sensor topográfico: clip, importación y mezcla.</summary>
  public class RadarSoundTests
  {
      [Test]
      public void DesignClip_ExistsAsMonoPcmAudio44k()
      {
          AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(RadarSoundInstaller.ClipPath);
          Assert.IsNotNull(clip, "Falta " + RadarSoundInstaller.ClipPath);
          Assert.AreEqual(1, clip.channels, "mono");
          Assert.AreEqual(44100, clip.frequency, "44.1 kHz");
          Assert.Greater(clip.length, 4f, "el radar del diseño dura 5 s, no es un tick");
      }

      [Test]
      public void DesignClip_IsImportedAsInterfaceOneShot()
      {
          AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(RadarSoundInstaller.ClipPath);
          AudioImporterSampleSettings s = importer.defaultSampleSettings;
          Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, s.loadType);
          Assert.AreEqual(AudioCompressionFormat.PCM, s.compressionFormat);
          Assert.AreEqual(44100, s.sampleRateOverride);
          Assert.IsTrue(s.preloadAudioData);
          Assert.IsTrue(importer.forceToMono);
      }

      [Test]
      public void DesignClip_IsNormalizedBelowFullScale()
      {
          AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(RadarSoundInstaller.ClipPath);
          var data = new float[clip.samples];
          Assert.IsTrue(clip.GetData(data, 0), "no se pudo leer el clip");

          float peak = 0f;
          for (int i = 0; i < data.Length; i++)
          {
              peak = Mathf.Max(peak, Mathf.Abs(data[i]));
          }

          // El diseño llega a -0.0 dBTP: sin normalizar satura la mezcla.
          Assert.Less(peak, 0.9f, "el pico debe quedar por debajo de -1 dBFS");
      }
  }
  ```

- [ ] **Step 3: Correr los tests para verificar que fallan** (Editor cerrado)

  `unity test --mode EditMode --filter "RadarSoundTests" -o Logs/s5-16-clip.xml`
  Esperado: **FAIL** — no compila, `RadarSoundInstaller` no existe.

- [ ] **Step 4: Escribir `RadarSoundInstaller` (solo importación)**

  `Assets/Scripts/Editor/RadarSoundInstaller.cs`:

  ```csharp
  using UnityEditor;
  using UnityEngine;

  /// <summary>S5-16 — Configuración del clip de radar del sensor topográfico (GDD 12).</summary>
  public static class RadarSoundInstaller
  {
      /// <summary>Clip del diseño (GDD 12, «Sensor Topográfico (Lateral)»).</summary>
      public const string ClipPath = "Assets/Audio/UI/radar.wav";

      [MenuItem("Tools/Rover-Dive/Audio/Importar radar del sensor topográfico")]
      public static void ConfigureClip()   // idempotente
      {
          AudioImporter importer = AssetImporter.GetAtPath(ClipPath) as AudioImporter;
          if (importer == null)
          {
              Debug.LogError("RadarSoundInstaller: no se pudo importar " + ClipPath);
              return;
          }

          AudioImporterSampleSettings settings = importer.defaultSampleSettings;
          settings.loadType = AudioClipLoadType.DecompressOnLoad;
          settings.compressionFormat = AudioCompressionFormat.PCM;
          settings.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
          settings.sampleRateOverride = 44100;
          settings.preloadAudioData = true;
          importer.defaultSampleSettings = settings;

          importer.forceToMono = true;
          importer.loadInBackground = false;
          importer.SaveAndReimport();
      }
  }
  ```

  > **Ojo con la API de Unity 6:** `AudioImporter.preloadAudioData` está **obsoleto y es error (CS0619)**, no warning: tumba la compilación del proyecto entero. `preloadAudioData` y `loadInBackground` viven ahora en `AudioImporterSampleSettings`; `forceToMono` sigue en `AudioImporter`.

- [ ] **Step 5: Correr el instalador y comprobar el `.meta`**

  ```bash
  "/Applications/Unity/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath . \
    -executeMethod RadarSoundInstaller.ConfigureClip -quit -logFile Logs/s5-16-import.log
  ls Assets/Audio/UI   # esperado: radar.wav y radar.wav.meta
  ```

- [ ] **Step 6: Correr los tests para verificar que pasan** — mismo comando del Step 3. Esperado: **PASS** los tres.

- [ ] **Step 7: Commit**

  ```bash
  git add Assets/Audio/UI Assets/Scripts/Editor/RadarSoundInstaller.cs* \
          Assets/Tests/Editor/RadarSoundTests.cs*
  git commit -m "feat(S5-16): importar y normalizar el radar del sensor topográfico"
  ```

---

## Task 2: `CabinAudioController` reproduce el radar

**Files:**
- Modify: `Assets/Scripts/Audio/CabinAudioController.cs` (campos tras `uiCues`, línea 95; `PlayRadar` tras `EnsureFluorescentSource`, línea 415)
- Modify: `Assets/Scripts/Editor/RadarSoundInstaller.cs` (añade `InstallInScene` / `ApplyClip` y el `[MenuItem]` de escena)
- Test: `Assets/Tests/Editor/RadarSoundTests.cs`

**Interfaces:**
- Consumes: `RadarSoundInstaller.ClipPath` (Task 1); `SetupSource(AudioSource, AudioMixerGroup, bool)` y `sfxGroup` de `CabinAudioController`.
- Produces: `CabinAudioController.PlayRadar()` — `void`; `CabinAudioController.RadarVolume` — `float` de solo lectura; campos privados `radarClip` (`AudioClip`), `radarVolume` (`float`, 0.7), `radarSource` (`AudioSource`); `RadarSoundInstaller.InstallInScene(Scene)` — `CabinAudioController`; `RadarSoundInstaller.ApplyClip()` — `bool`.

- [ ] **Step 1: Escribir los tests que fallan**

  Añadir a `Assets/Tests/Editor/RadarSoundTests.cs` (mismos `using` que Task 1):

  ```csharp
  [Test]
  public void RadarVolume_StaysBetweenTheAmbienceAndTheCriticalAlerts()
  {
      var go = new GameObject("Audio_S5-16_Test");
      var controller = go.AddComponent<CabinAudioController>();

      Assert.AreEqual(0.7f, controller.RadarVolume, 1e-3f);
      Assert.Greater(controller.RadarVolume, ReadVolume(controller, "ambientVolume"), "por encima del ambiente");
      Assert.Greater(controller.RadarVolume, ReadVolume(controller, "engineVolume"), "por encima del motor");
      Assert.Less(controller.RadarVolume, ReadVolume(controller, "alarmVolume"), "por debajo de la alarma");
      Assert.Less(controller.RadarVolume, ReadVolume(controller, "deathVolume"), "por debajo de la muerte");

      Object.DestroyImmediate(go);
  }

  [Test]
  public void PlayingTheRadar_UsesOneDedicatedVoice_AndNeverLoops()
  {
      var go = new GameObject("Audio_S5-16_Test");
      var controller = go.AddComponent<CabinAudioController>();
      AssignClip(controller, LoadDesignClip());

      controller.PlayRadar();
      AudioSource first = RadarVoice(controller);
      Assert.IsNotNull(first, "PlayRadar debe prender la voz del radar");
      Assert.AreEqual(LoadDesignClip(), first.clip, "debe sonar el clip del diseño");
      Assert.IsFalse(first.loop, "es una confirmación, nunca un bucle");
      Assert.AreEqual(controller.RadarVolume, first.volume, 1e-3f);

      controller.PlayRadar();
      Assert.AreSame(first, RadarVoice(controller), "la segunda resolución reutiliza la misma voz");
      Assert.AreEqual(1, CountSourcesUsing(controller, LoadDesignClip()), "no se encima otra voz");

      Object.DestroyImmediate(go);
  }

  [Test]
  public void RadarSource_RoutesToTheSfxGroup_LikeTheRestOfTheInterface()
  {
      var go = new GameObject("Audio_S5-16_Test");
      var controller = go.AddComponent<CabinAudioController>();
      AssignClip(controller, LoadDesignClip());

      controller.PlayRadar();
      AudioSource voice = RadarVoice(controller);
      Assert.AreEqual(ReadObject(controller, "sfxGroup"), voice.outputAudioMixerGroup);
      Assert.AreEqual(0f, voice.spatialBlend, 1e-3f, "es un sonido de interfaz, no del mundo");

      Object.DestroyImmediate(go);
  }

  [Test]
  public void SampleScene_HasTheRadarClipAssignedToTheAudioManager()
  {
      string sceneYaml = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");
      string guid = AssetDatabase.AssetPathToGUID(RadarSoundInstaller.ClipPath);
      Assert.AreNotEqual(string.Empty, guid, RadarSoundInstaller.ClipPath);
      Assert.That(sceneYaml, Does.Contain("guid: " + guid), "radarClip sin asignar en la escena");
  }

  // ── Utilidades ─────────────────────────────────────────────────────────

  private static AudioClip LoadDesignClip() =>
      AssetDatabase.LoadAssetAtPath<AudioClip>(RadarSoundInstaller.ClipPath);

  private static void AssignClip(CabinAudioController controller, AudioClip clip)
  {
      var serialized = new SerializedObject(controller);
      serialized.FindProperty("radarClip").objectReferenceValue = clip;
      serialized.ApplyModifiedProperties();
  }

  private static AudioSource RadarVoice(CabinAudioController controller) =>
      (AudioSource)typeof(CabinAudioController)
          .GetField("radarSource", System.Reflection.BindingFlags.Instance |
                                    System.Reflection.BindingFlags.NonPublic)
          .GetValue(controller);

  private static float ReadVolume(CabinAudioController controller, string field) =>
      (float)typeof(CabinAudioController)
          .GetField(field, System.Reflection.BindingFlags.Instance |
                            System.Reflection.BindingFlags.NonPublic)
          .GetValue(controller);

  private static object ReadObject(CabinAudioController controller, string field) =>
      typeof(CabinAudioController)
          .GetField(field, System.Reflection.BindingFlags.Instance |
                            System.Reflection.BindingFlags.NonPublic)
          .GetValue(controller);

  private static int CountSourcesUsing(CabinAudioController controller, AudioClip clip)
  {
      int count = 0;
      foreach (AudioSource source in controller.GetComponents<AudioSource>())
      {
          if (source.clip == clip) count++;
      }
      return count;
  }
  ```

- [ ] **Step 2: Correr los tests para verificar que fallan**

  `unity test --mode EditMode --filter "RadarSoundTests" -o Logs/s5-16-radar.xml`
  Esperado: **FAIL** — no compila, `RadarVolume` / `PlayRadar` no existen.

- [ ] **Step 3: Añadir los campos al controlador**

  En `Assets/Scripts/Audio/CabinAudioController.cs`, justo tras `private readonly UiCueQueue uiCues = new UiCueQueue();` (línea 95):

  ```csharp
  [Header("Sensor topográfico (S5-16)")]
  [Tooltip("Radar que confirma que el patrón de puntos del sensor lateral quedó resuelto (GDD 12).")]
  [SerializeField] private AudioClip radarClip;
  [Tooltip("Fuente del radar. Vacía: se crea una al arrancar, para no tener que tocar la escena.")]
  [SerializeField] private AudioSource radarSource;
  [Tooltip("Volumen de interfaz del radar: por encima del ambiente y del motor, por debajo de los avisos críticos.")]
  [SerializeField, Range(0f, 1f)] private float radarVolume = 0.7f;
  ```

- [ ] **Step 4: Implementar `PlayRadar`, `RadarVolume` y `EnsureRadarSource`**

  En `Assets/Scripts/Audio/CabinAudioController.cs`, tras `EnsureFluorescentSource()` (línea 415):

  ```csharp
  /// <summary>Volumen de interfaz del radar (S5-16), por debajo de los avisos críticos.</summary>
  public float RadarVolume => radarVolume;

  /// <summary>
  /// Radar del sensor topográfico (S5-16, GDD 12): suena al resolver el patrón de puntos. Va en su
  /// propia fuente y no por <see cref="PlaySFX"/>: un <c>PlayOneShot</c> de la fuente compartida mezcla
  /// voces y no se puede cortar, así que dos resoluciones seguidas solaparían dos radares de 5 s. Con
  /// fuente propia, la segunda reinicia la primera. Es un one-shot: nunca en bucle (Regla 1).
  /// </summary>
  public void PlayRadar()
  {
      EnsureRadarSource();
      if (radarSource == null || radarClip == null)
      {
          return;
      }

      radarSource.Stop();
      radarSource.clip = radarClip;
      radarSource.loop = false;
      radarSource.volume = radarVolume;
      radarSource.Play();
  }

  /// <summary>
  /// Garantiza la fuente del radar. Se crea aquí y no en la escena por el mismo motivo que
  /// <see cref="EnsureFluorescentSource"/>: añadir AudioSource serializadas al gestor obligaría a
  /// editar el YAML de SampleScene. Es idempotente.
  /// </summary>
  private void EnsureRadarSource()
  {
      if (radarSource == null)
      {
          radarSource = gameObject.AddComponent<AudioSource>();
      }

      SetupSource(radarSource, sfxGroup, false);
  }
  ```

- [ ] **Step 5: Añadir el instalador de escena**

  En `Assets/Scripts/Editor/RadarSoundInstaller.cs`, añadir tras `ConfigureClip()`:

  ```csharp
  private const string ScenePath = "Assets/Scenes/SampleScene.unity";

  [MenuItem("Tools/Rover-Dive/Audio/Instalar radar del sensor topográfico en SampleScene")]
  public static void InstallInSampleScene()
  {
      var scene = UnityEditor.SceneManagement.EditorSceneManager
          .OpenScene(ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
      if (InstallInScene(scene) != null)
      {
          UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
          UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
      }
  }

  /// <summary>Como <see cref="InstallInSampleScene"/>, pero reporta si la escena quedó con el clip.</summary>
  public static bool ApplyClip()
  {
      var scene = UnityEditor.SceneManagement.EditorSceneManager
          .OpenScene(ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
      CabinAudioController audio = InstallInScene(scene);
      if (audio == null)
      {
          return false;
      }

      UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
      UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
      return true;
  }

  /// <summary>Asigna el clip de radar al <see cref="CabinAudioController"/> de <paramref name="scene"/>.</summary>
  public static CabinAudioController InstallInScene(UnityEngine.SceneManagement.Scene scene)
  {
      AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
      if (clip == null)
      {
          Debug.LogError("[RadarSoundInstaller] No se encontró el clip en " + ClipPath + ".");
          return null;
      }

      CabinAudioController audio = Object.FindFirstObjectByType<CabinAudioController>();
      if (audio == null)
      {
          Debug.LogError("[RadarSoundInstaller] No hay CabinAudioController en la escena.");
          return null;
      }

      var serialized = new SerializedObject(audio);
      SerializedProperty property = serialized.FindProperty("radarClip");
      if (property == null)
      {
          Debug.LogError("[RadarSoundInstaller] CabinAudioController no declara 'radarClip'.");
          return null;
      }

      if (property.objectReferenceValue != clip)
      {
          property.objectReferenceValue = clip;
          serialized.ApplyModifiedProperties();
          Debug.Log("[RadarSoundInstaller] Clip de radar asignado al CabinAudioController.");
      }

      EditorUtility.SetDirty(audio);
      return audio;
  }
  ```

  `ConfigureClip()` debe llamarse al abrir el menú de escena: añadir `ConfigureClip();` como primera línea de `InstallInSampleScene()` y de `ApplyClip()`.

- [ ] **Step 6: Correr el instalador de escena**

  ```bash
  "/Applications/Unity/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath . \
    -executeMethod RadarSoundInstaller.ApplyClip -quit -logFile Logs/s5-16-scene.log
  grep -n "radarClip" Assets/Scenes/SampleScene.unity   # esperado: radarClip: {fileID: 8300000, guid: ..., type: 3}
  ```

- [ ] **Step 7: Correr los tests para verificar que pasan** — mismo comando del Step 2. Esperado: **PASS** los siete.

- [ ] **Step 8: Commit**

  ```bash
  git add Assets/Scripts/Audio/CabinAudioController.cs* \
          Assets/Scripts/Editor/RadarSoundInstaller.cs* \
          Assets/Tests/Editor/RadarSoundTests.cs* Assets/Scenes/SampleScene.unity
  git commit -m "feat(S5-16): voz de radar en CabinAudioController y clip en la escena"
  ```

---

## Task 3: El radar suena al resolver el patrón de la pantalla lateral

**Files:**
- Modify: `Assets/Scripts/Sensors/SensorScreen.cs` (`HandleMinigameSolved`, línea 376)
- Test: `Assets/Tests/Editor/RadarSoundTests.cs`

**Interfaces:**
- Consumes: `CabinAudioController.PlayRadar()` y `CabinAudioController.Instance` (Task 2); `ISensorMinigame.Solved` (`event Action<float>`); `SensorScreen.Configure(SensorType, VehicleSensorController, Renderer[], TextMesh)`, `BeginFocus()`, `EndFocus()`.
- Produces: nada nuevo. `SensorScreen` dispara el radar sin cambiar su firma ni su comportamiento observable.

- [ ] **Step 1: Escribir los tests que fallan**

  Añadir a `Assets/Tests/Editor/RadarSoundTests.cs`. El patrón se resuelve con la API pública del minijuego, igual que en `LeftSensorMinigameTests`: `SetTargets(0, 4, 8)` y tres `PointerMove` que barren 0→4→8.

  ```csharp
  [Test]
  public void SolvingTheLateralPattern_PlaysTheRadarSound()
  {
      var root = new GameObject("RadarTests_Root");
      var audio = NewAudioController(root);
      AssignClip(audio, LoadDesignClip());
      SensorScreen lateral = NewScreen(root, SensorType.Izquierdo);
      LeftSensorMinigame minigame = lateral.gameObject.AddComponent<LeftSensorMinigame>();

      lateral.BeginFocus();                       // el jugador mira la pantalla
      minigame.Begin();                           // sin sensor en escena la pantalla no lo abre sola
      minigame.Pattern.SetTargets(0, 4, 8);
      minigame.PointerDown(minigame.GetPointPosition(0));
      minigame.PointerMove(minigame.GetPointPosition(4));
      minigame.PointerMove(minigame.GetPointPosition(8));   // resuelve

      AudioSource voice = RadarVoice(audio);
      Assert.IsNotNull(voice, "resolver el patrón debe prender el radar");
      Assert.AreEqual(LoadDesignClip(), voice.clip, "debe sonar el clip del diseño");
      Assert.IsFalse(voice.loop, "es una confirmación, nunca un bucle");

      Object.DestroyImmediate(root);
  }

  [Test]
  public void SolvingTheFrontPattern_StaysSilent()
  {
      var root = new GameObject("RadarTests_Root");
      var audio = NewAudioController(root);
      AssignClip(audio, LoadDesignClip());
      SensorScreen front = NewScreen(root, SensorType.Frente);
      var minigame = front.gameObject.AddComponent<ProvisionalSensorMinigame>();

      front.BeginFocus();
      minigame.Begin();
      minigame.Solve();

      Assert.IsNull(RadarVoice(audio), "el radar es del sensor topográfico, no del frontal");

      Object.DestroyImmediate(root);
  }

  [Test]
  public void CancellingThePattern_PlaysNoRadar()
  {
      var root = new GameObject("RadarTests_Root");
      var audio = NewAudioController(root);
      AssignClip(audio, LoadDesignClip());
      SensorScreen lateral = NewScreen(root, SensorType.Izquierdo);
      LeftSensorMinigame minigame = lateral.gameObject.AddComponent<LeftSensorMinigame>();

      lateral.BeginFocus();
      minigame.Begin();                         // sin sensor en escena la pantalla no lo abre sola
      minigame.Pattern.SetTargets(0, 4, 8);
      minigame.PointerDown(minigame.GetPointPosition(0));
      minigame.PointerMove(minigame.GetPointPosition(4));    // a medias
      lateral.EndFocus();                                    // cancela

      Assert.IsNull(RadarVoice(audio), "cancelar no confirmó nada: no suena el radar");
      Assert.IsFalse(minigame.IsActive, "salir abandona el intento");

      Object.DestroyImmediate(root);
  }

  [Test]
  public void SolvingTwice_ReusesOneVoice()
  {
      var root = new GameObject("RadarTests_Root");
      var audio = NewAudioController(root);
      AssignClip(audio, LoadDesignClip());
      SensorScreen lateral = NewScreen(root, SensorType.Izquierdo);
      LeftSensorMinigame minigame = lateral.gameObject.AddComponent<LeftSensorMinigame>();

      lateral.BeginFocus();
      minigame.Begin();                         // sin sensor en escena la pantalla no lo abre sola
      minigame.Pattern.SetTargets(0, 4, 8);
      minigame.PointerDown(minigame.GetPointPosition(0));
      minigame.PointerMove(minigame.GetPointPosition(4));
      minigame.PointerMove(minigame.GetPointPosition(8));
      AudioSource first = RadarVoice(audio);

      // La pantalla no reabre el intento sin un sensor en escena: se reinicia a mano, como haría
      // el jugador al volver a mirar la pantalla con el sensor conectado.
      minigame.Begin();
      minigame.Pattern.SetTargets(0, 4, 8);
      minigame.PointerDown(minigame.GetPointPosition(0));
      minigame.PointerMove(minigame.GetPointPosition(4));
      minigame.PointerMove(minigame.GetPointPosition(8));

      Assert.AreSame(first, RadarVoice(audio), "una sola voz: la segunda resolución reinicia, no encima");
      Assert.AreEqual(1, CountSourcesUsing(audio, LoadDesignClip()));

      Object.DestroyImmediate(root);
  }

  [Test]
  public void WithoutAnAudioController_SolvingStillWorks()
  {
      ClearSingleton();
      var root = new GameObject("RadarTests_Root");
      SensorScreen lateral = NewScreen(root, SensorType.Izquierdo);
      LeftSensorMinigame minigame = lateral.gameObject.AddComponent<LeftSensorMinigame>();

      lateral.BeginFocus();
      minigame.Begin();                         // sin sensor en escena la pantalla no lo abre sola
      minigame.Pattern.SetTargets(0, 4, 8);

      Assert.DoesNotThrow(() =>
      {
          minigame.PointerDown(minigame.GetPointPosition(0));
          minigame.PointerMove(minigame.GetPointPosition(4));
          minigame.PointerMove(minigame.GetPointPosition(8));
      });

      Object.DestroyImmediate(root);
  }

  // ── Utilidades de escena ───────────────────────────────────────────────

  [SetUp]
  public void SetUp()
  {
      // El singleton es estático y otra suite puede haber dejado uno vivo apuntando a un
      // GameObject ya destruido: se limpia antes de cada prueba de esta clase.
      ClearSingleton();
  }

  [TearDown]
  public void TearDown()
  {
      ClearSingleton();
  }

  private static CabinAudioController NewAudioController(GameObject root)
  {
      var go = new GameObject("Audio_S5-16_Test");
      go.transform.SetParent(root.transform, false);
      var controller = go.AddComponent<CabinAudioController>();
      if (CabinAudioController.Instance != controller)
      {
          typeof(CabinAudioController)
              .GetMethod("Awake", System.Reflection.BindingFlags.Instance |
                                  System.Reflection.BindingFlags.NonPublic)
              .Invoke(controller, null);
      }
      return controller;
  }

  private static SensorScreen NewScreen(GameObject root, SensorType type)
  {
      var go = new GameObject("Sensor_" + type);
      go.transform.SetParent(root.transform, false);
      var screen = go.AddComponent<SensorScreen>();
      screen.Configure(type, null, null, null);
      return screen;
  }

  private static void ClearSingleton()
  {
      typeof(CabinAudioController)
          .GetProperty("Instance", System.Reflection.BindingFlags.Public |
                                    System.Reflection.BindingFlags.Static)
          .SetValue(null, null);
  }
  ```

  > `ProvisionalSensorMinigame` ya tiene `Begin()` y `Solve()` públicos (`Assets/Scripts/Sensors/ProvisionalSensorMinigame.cs`): es el minijuego del Sensor Derecho, que basta para probar que el filtro deja calladas las otras pantallas.

- [ ] **Step 2: Correr los tests para verificar que fallan**

  `unity test --mode EditMode --filter "RadarSoundTests" -o Logs/s5-16-hook.xml`
  Esperado: **FAIL** sobre `SolvingTheLateralPattern_PlaysTheRadarSound` (el radar no suena: `radarSource` queda nulo).

- [ ] **Step 3: Enganchar el radar en `SensorScreen`**

  En `Assets/Scripts/Sensors/SensorScreen.cs`, `HandleMinigameSolved` (línea 376), tras el `if (!IsFocused) return;` y antes de `RefreshStatus()`:

  ```csharp
  PlayRadarConfirmation();
  ```

  Y junto a `PlayScreenActivationSound` (línea 244), el nuevo método:

  ```csharp
  /// <summary>
  /// Radar del sensor topográfico (S5-16, GDD 12): suena cuando el jugador resuelve el patrón de
  /// puntos de la pantalla lateral. Solo el Sensor Izquierdo lo tiene; el frontal, el trasero y la
  /// interferencia llevan su propio sonido en otras HUs, así que una pantalla de otro tipo se queda
  /// callada. En la cabina sin <see cref="CabinAudioController"/> (tests, escena de pruebas) no hace
  /// nada: el minijuego sigue funcionando igual.
  /// </summary>
  private void PlayRadarConfirmation()
  {
      if (sensorType != SensorType.Izquierdo)
      {
          return;
      }

      CabinAudioController audio = CabinAudioController.Instance;
      if (audio != null)
      {
          audio.PlayRadar();
      }
  }
  ```

  No se toca `LeftSensorMinigame`, `PatternLock` ni `LeftSensorScreenView`: el radar es un observador del `Solved` que ya existía (Regla 4).

- [ ] **Step 4: Correr los tests para verificar que pasan** — mismo comando del Step 2. Esperado: **PASS** los doce.

- [ ] **Step 5: Correr la suite EditMode completa**

  `unity test --mode EditMode -o Logs/s5-16-full.xml`
  Esperado: los 12 de `RadarSoundTests` en verde y **ningún fallo nuevo** respecto a `main`. Los 7 fallos preexistentes de `main` (4 de `LeftSensorMinigameTests`, 1 de `RearSensorScreenViewTests`, 2 de movimiento en `SampleSceneHierarchyTests`) siguen siendo los mismos; se confirma con `git archive` del merge-base + la misma suite si aparece alguno más.

- [ ] **Step 6: Commit**

  ```bash
  git add Assets/Scripts/Sensors/SensorScreen.cs* Assets/Tests/Editor/RadarSoundTests.cs*
  git commit -m "feat(S5-16): el radar suena al resolver el patrón del sensor topográfico"
  ```

---

## Verificación final

- `RadarSoundTests`: **12/12 en verde** (EditMode).
- Suite EditMode completa: sin fallos nuevos frente a `main`.
- `grep -n "radarClip" Assets/Scenes/SampleScene.unity` devuelve la referencia al GUID de `radar.wav`.
- `Assets/Audio/UI/radar.wav`: 5.00 s, mono, 44.1 kHz, PCM 16-bit, −20.9 LUFS / −6.9 dBTP.

## Fuera de alcance

- Los sonidos de las demás pantallas de los sensores (flotante, estática, panel de energía/oxígeno).
- Los cuatro avisos de los minijuegos (clic, acierto, error y reinicio).
- El trazado, la duración y los efectos del sensor topográfico.
- La mezcla final del juego.