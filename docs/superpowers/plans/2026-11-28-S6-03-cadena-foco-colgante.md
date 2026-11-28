# S6-03 — El tintineo de la cadena del foco colgante

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que la cadena del foco colgante suene con el clip del diseño cada vez que el foco se mece por la física —avanzar, frenar, girar, entrar en pendiente—, con más presencia cuanto más brusco es el movimiento, y en silencio cuando el foco está quieto.

**Architecture:** El foco ya se mece por física (`HangingLamp`, ConfigurableJoint sobre un soporte cinemático) pero no está serializado en la escena: lo construye en runtime `CabinTestRig` vía `HangingLamp.CreatePlaceholder`. La HU añade tres piezas: (1) dos tintineos de 0.80 s recortados del clip del diseño y normalizados a −26 LUFS; (2) una voz dedicada en `CabinAudioController` (`PlayChainRattle(float intensity)`) que alterna los dos clips y mapea la intensidad a 0.65–0.75 de volumen; (3) `HangingLamp.SwingAngle` —lectura geométrica del balanceo dentro de la cabina, sin tocar fuerzas— y `HangingLampRattle`, que convierte ese ángulo en "excursión" (diferencia entre una media rápida y una lenta) y dispara cuando la excursión supera 9°, con pico-sostén de 0.2 s y cadencia máxima de un tintineo cada 0.8 s.

**Tech Stack:** Unity 6000.0.83f1, C#, `AudioSource` / `AudioMixerGroup` (grupo `SFX` de `RoverAudioMixer.mixer`), NUnit EditMode, ffmpeg 9.0.1 (`loudnorm`, `atrim`, `volume`).

**Spec:** `~/Documents/rover-dive/user-stories/s6.md` § S6-03; GDD § 12 «Foco Colgante»; receta de edición de clips en `docs/audio-levels-reference.md`.

## Global Constraints

- Épica M-05; Sprint S6 (colchón 30/11–04/12); **1 SP**; asignado Noé; revisor Tobias. Rama `feature/S6-03-cadena-foco-colgante` (base `main`).
- **Máximo 2 SP por HU** (SCRUM.md). Esta HU es 1 SP: no crece.
- **La HU es autosuficiente**: los IDs de otras HUs solo viven en `Bloqueada por`, `Desbloquea a` y `Alcance (Fuera)`; nunca en el cuerpo.
- **Regla 1:** el clip es el del diseño y se dispara por el movimiento del foco, nunca por un temporizador.
- **Regla 2:** si el foco no se mueve no suena; la cadena **no** es un bucle de ambiente (`loop = false` siempre).
- **Regla 3:** la intensidad acompaña al movimiento y nunca tapa los avisos críticos.
- **Regla 4:** esta HU **no cambia la física ni el movimiento del foco**; solo lee su ángulo y le pone sonido.
- **Clips finales:** mono, PCM 16-bit, **44.1 kHz**, **0.800 s**, **−26.0 LUFS**, techo de proyecto −1.5 dBTP (medidos: TP −11.46 y −9.59 dBTP), DC 0.000000. Origen: `~/Downloads/chain_rattle_effect.wav` (18.482 s, estéreo 96 kHz 24-bit, −24.57 LUFS).
- **Volumen en la fuente:** `chainRattleMinVolume = 0.65`, `chainRattleMaxVolume = 0.75` → resultante **−32.7 a −31.5 LUFS** con el master a −3 dB. Escalera de faders: ambiente 0.45 < motor 0.60 < música de aviso 0.65 = **cadena mín. 0.65** < interfaz 0.70 < **cadena máx. 0.75** < impacto 0.80 < alarma 0.85 < muerte 1.00.
- **Instalador re-ejecutable, nunca YAML a mano.** `.meta` obligatorio en todo archivo nuevo (`.cs`, `.wav`); `git status` limpio antes de stagear.
- **Pruebas por cableado, no por audio audible** (en batchmode no hay dispositivo de salida): qué fuente, qué clip, `loop`, volumen, grupo del mixer y cuántos tintineos disparó el componente.
- **No retocar clips de otras HUs.** Si aparece uno mal nivelado es hallazgo para el PM, no edición silenciosa.

## Review Focus

Cinco clases de entrada/fallo que la historia implica y que ningún test cubre hoy; cada una se ancla a la tarea que posee el código.

1. **Crucero sostenido con el temblor del motor.** `HangingLamp.Tick` aplica un ruido Perlin (`tremor`) al foco mientras el vehículo avanza, así que el foco nunca está perfectamente quieto: no puede tintinear sin parar (medido con el detector de este plan: **0 tintineos en 10 s a 5 m/s**). → Task 3.
2. **Foco ladeado y quieto en una pendiente.** En pendiente el foco queda inclinado de forma estática; estar ladeado no es mecerse (medido: **0 tintineos en 8 s asentado**). → Task 3.
3. **Recarga del nivel.** `CabinTestRig` reconstruye la cabina y crea otro foco en cada carga: no pueden quedar dos disparadores ni dos voces sonando a la vez. → Task 2 (una sola voz) y Task 3 (el disparador vive con su foco).
4. **Escena sin `CabinAudioController`** (escenas de prueba, arranque a medias): tickear el foco no puede lanzar excepción ni cortar la partida. → Task 3.
5. **Instalador no ejecutado o clips vacíos:** la cadena no sintetiza un sustituto ni lanza excepción; se queda en silencio, que deja visible el fallo de importación. → Task 2.

## Decisiones explícitas

| Supuesto / valor | Lo que hay realmente | Sustitución que hace este plan | Ratifica |
|---|---|---|---|
| «El foco colgante ya se mueve con la física del vehículo» | Cierto, pero **no está en `SampleScene` ni en ningún prefab**: solo existe en runtime, creado por `CabinTestRig.BuildTestCabin` → `HangingLamp.CreatePlaceholder` | El disparador se añade en la fábrica del foco (lo hereda cualquier foco futuro) y el clip se asigna al `CabinAudioController` que sí está serializado | PM |
| «El clip del diseño está en la carpeta de audio en la nube» | El entregado en `~/Downloads/chain_rattle_effect.wav` mide 18.482 s, 96 kHz, 24-bit, estéreo, −24.57 LUFS; se toma como el mismo activo del GDD | Se trabaja con el archivo entregado, identificado por su medida; no se descarga el de Drive | PM |
| El GDD entrega **un** clip de 18.48 s | Son **cinco tintineos** separados por silencio (0.25–1.30, 3.29–4.22, 7.00–8.67, 10.36–14.34, 16.26–18.13); reproducirlo entero pondría un tintineo de 18 s con cuatro silencios por cada balanceo | Se extraen **dos** tintineos de 0.80 s —7.00→7.78 (ataque −32.2 dBFS, 74 % de la energía en el primer 30 %) y 16.23→17.03— y se alternan, igual que los dos clips de Impacto | PM |
| El GDD no fija umbrales ni cadencia | — | Umbral **9°** de excursión, liberación **4.5°**, excursión plena **25°**, pico-sostén **0.2 s**, cadencia **0.8 s**, medias **0.06 s / 0.45 s**, volumen **0.65–0.75**. Todos medidos sobre el rig de pruebas a 50 Hz | PM |
| El Escenario 4 nombra «el aviso crítico» | La mezcla final está fuera del alcance de la HU | Se ancla al **orden de volúmenes** contra alarma (0.85) y muerte (1.00), como el resto de la banda de efectos | PM |

---

### Task 1: Los dos tintineos del diseño, medidos e importados

**Files:**
- Create: `Assets/Audio/SFX/chain_rattle_1_effect.wav` (+ `.meta`)
- Create: `Assets/Audio/SFX/chain_rattle_2_effect.wav` (+ `.meta`)
- Create: `Assets/Scripts/Editor/ChainRattleInstaller.cs` (+ `.meta`)
- Create: `Assets/Tests/Editor/ChainRattleAudioTests.cs` (+ `.meta`)
- Modify: `docs/audio-levels-reference.md` (fila de la tabla + nota S6-03)

**Interfaces:**
- Consumes: nada previo (primera tarea).
- Produces: `ChainRattleInstaller.Chain1ClipPath` y `ChainRattleInstaller.Chain2ClipPath` (const `string`, `"Assets/Audio/SFX/chain_rattle_1_effect.wav"` y `..._2_effect.wav"`); `public static void ConfigureClips()` (idempotente).

- [ ] **Step 1: Escribe los tests que fallan (los dos clips y su importación)**

```csharp
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

/// <summary>S6-03 — El tintineo de la cadena del foco colgante: clips del diseño, voz, balance y disparo por física.</summary>
public class ChainRattleAudioTests
{
    private const float Dt = 0.02f;

    // ── Task 1: los clips del diseño ──────────────────────────────────────

    [Test]
    public void BothClips_AreTheTrimmedDesignRattles_InMono44100()
    {
        AssertClip(ChainRattleInstaller.Chain1ClipPath);
        AssertClip(ChainRattleInstaller.Chain2ClipPath);
    }

    [Test]
    public void BothClips_StayUnderTheProjectPeakCeiling_AndCarryNoDC()
    {
        foreach (string path in BothPaths())
        {
            AudioClip clip = Load(path);
            var data = new float[clip.samples * clip.channels];
            Assert.IsTrue(clip.GetData(data, 0), "no se pudo leer " + path);

            float peak = 0f;
            double sum = 0;
            foreach (float sample in data)
            {
                peak = Mathf.Max(peak, Mathf.Abs(sample));
                sum += sample;
            }

            Assert.Less(peak, 0.71f, "techo del proyecto a −24 LUFS: −3 dBFS en " + path);
            Assert.Less(System.Math.Abs(sum / data.Length), 0.001, "el clip no puede traer DC: " + path);
        }
    }

    [Test]
    public void ConfigureClips_LeavesBothImportersAsMonoPcmSfx()
    {
        ChainRattleInstaller.ConfigureClips();   // idempotente: reescribe los mismos valores

        foreach (string path in BothPaths())
        {
            AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(path);
            Assert.IsNotNull(importer, "el clip debe existir: " + path);

            AudioImporterSampleSettings s = importer.defaultSampleSettings;
            Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, s.loadType, path);
            Assert.AreEqual(AudioCompressionFormat.PCM, s.compressionFormat, path);
            Assert.AreEqual(AudioSampleRateSetting.OverrideSampleRate, s.sampleRateSetting, path);
            Assert.AreEqual(44100, s.sampleRateOverride, path);
            Assert.IsTrue(s.preloadAudioData, path);
            Assert.IsTrue(importer.forceToMono, path);
            Assert.IsFalse(importer.loadInBackground, path);
        }
    }

    // ── Utilidades ────────────────────────────────────────────────────────

    private static string[] BothPaths() => new[]
    {
        ChainRattleInstaller.Chain1ClipPath,
        ChainRattleInstaller.Chain2ClipPath
    };

    private static AudioClip Load(string path)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        Assert.IsNotNull(clip, "Falta " + path);
        return clip;
    }

    private static void AssertClip(string path)
    {
        AudioClip clip = Load(path);
        Assert.AreEqual(1, clip.channels, path + " debe ser mono");
        Assert.AreEqual(44100, clip.frequency, path + " debe ser 44.1 kHz");
        Assert.AreEqual(0.80f, clip.length, 0.01f, path + " es un tintineo de 0.80 s, no el clip de 18 s");
    }
}
```

- [ ] **Step 2: Corre el test y verifica que falla**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "ChainRattleAudioTests"`
Expected: FAIL — `ChainRattleInstaller` no existe (error de compilación).

- [ ] **Step 3: Producen los dos tintineos con la receta del proyecto**

```bash
FF=~/.hermes/tools/ffmpeg-9.0.1-darwin-arm64/ffmpeg

# Tintineo 1: burst 7.00–8.67 del original (ataque fuerte, 74 % de la energía en 0.5 s)
"$FF" -y -i ~/Downloads/chain_rattle_effect.wav \
  -af "atrim=start=6.98:end=7.78,asetpts=N/SR/TB,highpass=f=15,afade=t=in:st=0:d=0.005,afade=t=out:st=0.60:d=0.20" \
  -ar 44100 -ac 1 -c:a pcm_s16le "$TMPDIR/s603_chain1_raw.wav"
"$FF" -hide_banner -nostats -i "$TMPDIR/s603_chain1_raw.wav" \
  -af loudnorm=I=-26:TP=-1.5:print_format=json -f null - 2>&1 | grep input_i
# medido: input_i = −25.14 → ganancia −0.86 dB (objetivo −26.0)

# Tintineo 2: burst 16.26–18.13
"$FF" -y -i ~/Downloads/chain_rattle_effect.wav \
  -af "atrim=start=16.23:end=17.03,asetpts=N/SR/TB,highpass=f=15,afade=t=in:st=0:d=0.005,afade=t=out:st=0.60:d=0.20" \
  -ar 44100 -ac 1 -c:a pcm_s16le "$TMPDIR/s603_chain2_raw.wav"
"$FF" -hide_banner -nostats -i "$TMPDIR/s603_chain2_raw.wav" \
  -af loudnorm=I=-26:TP=-1.5:print_format=json -f null - 2>&1 | grep input_i
# medido: input_i = −29.02 → ganancia +3.02 dB (objetivo −26.0)

# Ganancia lineal (clips de 0.8 s: loudnorm no es estable, se desplaza con volume)
"$FF" -y -i "$TMPDIR/s603_chain1_raw.wav" -af "volume=-0.86dB" -ar 44100 -ac 1 -c:a pcm_s16le Assets/Audio/SFX/chain_rattle_1_effect.wav
"$FF" -y -i "$TMPDIR/s603_chain2_raw.wav" -af "volume=3.02dB" -ar 44100 -ac 1 -c:a pcm_s16le Assets/Audio/SFX/chain_rattle_2_effect.wav
```

Verificación obligatoria (si tu ffmpeg imprime otro `input_i`, usa **ese** en la ganancia y comprueba que el resultado sigue en −26.0 ±0.2):

```bash
for f in chain_rattle_1_effect chain_rattle_2_effect; do
  echo "== $f"
  "$FF" -hide_banner -nostats -i "Assets/Audio/SFX/$f.wav" -af loudnorm=I=-26:TP=-1.5:print_format=json -f null - 2>&1 | grep -E 'input_i|input_tp'
  "$FF" -hide_banner -nostats -i "Assets/Audio/SFX/$f.wav" -af astats=measure_overall=DC_offset:measure_perchannel=none -f null - 2>&1 | grep -i "DC offset"
  afinfo "Assets/Audio/SFX/$f.wav" | grep -E "Data format|estimated duration"
done
```

Esperado (**estas son las cifras medidas en el plan**):

| Archivo | Loudness | True Peak | DC | Formato | Duración |
|---|---|---|---|---|---|
| `chain_rattle_1_effect.wav` | −25.98 LUFS | −11.46 dBTP | −0.000000 | 1 ch, 44100 Hz, Int16 | 0.800000 s |
| `chain_rattle_2_effect.wav` | −26.02 LUFS | −9.59 dBTP | 0.000000 | 1 ch, 44100 Hz, Int16 | 0.800000 s |

Primer y último sample a 0 (`afade` de entrada y salida), pico de muestra 0.28 y 0.33 (−11.0 y −9.5 dBFS): ningún clic de empalme.

- [ ] **Step 4: Implementa `ChainRattleInstaller` (solo clips e importación)**

Sigue el patrón exacto de `ImpactClipInstaller`: constantes `Chain1ClipPath`/`Chain2ClipPath`, `ConfigureClips()` con `AssetImporter.GetAtPath`, `loadType = DecompressOnLoad`, `compressionFormat = PCM`, `sampleRateSetting = OverrideSampleRate`, `sampleRateOverride = 44100`, `preloadAudioData = true` (**dentro de `defaultSampleSettings`**: en Unity 6 la propiedad vieja del `AudioImporter` es CS0619 y tumba la compilación), `forceToMono = true`, `loadInBackground = false`, `SaveAndReimport()`. Un `[MenuItem("Tools/Rover-Dive/Audio/Importar clips de la cadena del foco")]` para `ConfigureClips`. `ConfigureClip` privado que registre con `Debug.LogError` si el clip no existe y degrade sin lanzar.

- [ ] **Step 5: Corre el test y verifica que pasa**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "ChainRattleAudioTests"`
Expected: PASS (3 tests).

- [ ] **Step 6: Documenta la medición**

En `docs/audio-levels-reference.md`, añade a la tabla de «Los WAV del proyecto»:

```markdown
| `Assets/Audio/SFX/chain_rattle_1_effect.wav` | −26.0 | −11.46 | 0.65–0.75 | SFX | −32.7 a −31.5 LUFS |
| `Assets/Audio/SFX/chain_rattle_2_effect.wav` | −26.0 | −9.59 | 0.65–0.75 | SFX | −32.7 a −31.5 LUFS |
```

y una nota «Cadena del foco colgante (S6-03)» que diga: el clip del diseño llegó en 18.482 s (estéreo 96 kHz 24-bit, −24.57 LUFS) y contiene cinco tintineos separados por silencio; se extrajeron **dos** de 0.80 s (7.00→7.78 y 16.23→17.03), mono 44.1 kHz, fundidos de 5 ms / 200 ms, `highpass=f=15` para el DC, y se nivelaron con ganancia lineal a −26.0 LUFS. El volumen va de 0.65 (excursión mínima) a 0.75 (movimiento brusco): −32.7 a −31.5 LUFS, 6.2–7.4 dB por encima del motor (−38.9) y del ambiente calmado (−38.9), 1.2–2.4 dB sobre el ambiente tenso (−33.9) y por debajo de la respiración crítica (−29.1), el impacto (−29.9) y la alarma (−25.4). El recorrido de volumen es corto a propósito (1.2 dB): lo que cuenta la intensidad es **cuántas veces** tintinea, no cuánto sube el fader.

- [ ] **Step 7: Commit**

```bash
git add Assets/Audio/SFX/chain_rattle_1_effect.wav Assets/Audio/SFX/chain_rattle_1_effect.wav.meta \
        Assets/Audio/SFX/chain_rattle_2_effect.wav Assets/Audio/SFX/chain_rattle_2_effect.wav.meta \
        Assets/Scripts/Editor/ChainRattleInstaller.cs Assets/Scripts/Editor/ChainRattleInstaller.cs.meta \
        Assets/Tests/Editor/ChainRattleAudioTests.cs Assets/Tests/Editor/ChainRattleAudioTests.cs.meta \
        docs/audio-levels-reference.md
git commit -m "feat(S6-03): los dos tintineos del diseño recortados y normalizados"
```

---

### Task 2: La voz de la cadena y su instalación en la escena

**Files:**
- Modify: `Assets/Scripts/Audio/CabinAudioController.cs` (junto al bloque de Impacto, S6-06)
- Modify: `Assets/Scripts/Editor/ChainRattleInstaller.cs` (instalación en escena)
- Test: `Assets/Tests/Editor/ChainRattleAudioTests.cs`

**Interfaces:**
- Consumes: `ChainRattleInstaller.Chain1ClipPath` / `Chain2ClipPath` (Task 1); `sfxGroup`, `SetupSource`, `EnsureEffectSource` de `CabinAudioController`.
- Produces:
  - `public void CabinAudioController.PlayChainRattle(float intensity)` — `intensity` 0..1, recortada a ese rango.
  - `public float CabinAudioController.ChainRattleMinVolume` → 0.65; `public float CabinAudioController.ChainRattleMaxVolume` → 0.75.
  - Campos serializados `chainRattleClip1`, `chainRattleClip2`, `chainRattleSource`, `chainRattleMinVolume`, `chainRattleMaxVolume`.
  - `public static CabinAudioController ChainRattleInstaller.InstallInScene(Scene scene)`; `public static void ChainRattleInstaller.InstallInSampleScene()`.

- [ ] **Step 1: Escribe los tests que fallan (voz, alternancia, intensidad, balance, escena)**

Añade al archivo, antes de la sección de utilidades:

```csharp
    // ── Task 2: la voz de la cadena ───────────────────────────────────────

    [Test]
    public void PlayChainRattle_PlaysTheDesignClipInItsOwnVoice_AsAOneShot()
    {
        audio.PlayChainRattle(1f);
        AudioSource voice = Voice();

        Assert.IsNotNull(voice, "el tintineo debe prender su propia voz");
        Assert.AreEqual(Load(ChainRattleInstaller.Chain1ClipPath), voice.clip, "suena el clip del diseño");
        Assert.IsFalse(voice.loop, "un tintineo, nunca un bucle (Regla 2)");
        Assert.AreEqual(audio.ChainRattleMaxVolume, voice.volume, 1e-3f);
        Assert.AreEqual(0f, voice.spatialBlend, 1e-3f, "es un sonido de cabina, no del mundo");
    }

    [Test]
    public void TwoRattles_AlternateTheTwoClips_AndTheThirdStartsOver()
    {
        AudioClip first = Load(ChainRattleInstaller.Chain1ClipPath);
        AudioClip second = Load(ChainRattleInstaller.Chain2ClipPath);

        audio.PlayChainRattle(1f);
        Assert.AreEqual(first, Voice().clip, "el primer tintineo es el 1");

        audio.PlayChainRattle(1f);
        Assert.AreEqual(second, Voice().clip, "el segundo no repite el mismo clip");

        audio.PlayChainRattle(1f);
        Assert.AreEqual(first, Voice().clip, "la alternancia vuelve a empezar");
    }

    [Test]
    public void EveryRattleReusesOneVoice_ItNeverStacks()
    {
        audio.PlayChainRattle(1f);
        AudioSource firstVoice = Voice();

        audio.PlayChainRattle(1f);

        Assert.AreSame(firstVoice, Voice(), "un tintineo a la vez: reutiliza la voz");
        Assert.LessOrEqual(CountSourcesWithClip(audio, Load(ChainRattleInstaller.Chain1ClipPath)), 1);
        Assert.LessOrEqual(CountSourcesWithClip(audio, Load(ChainRattleInstaller.Chain2ClipPath)), 1);
    }

    [Test]
    public void Intensity_MapsBetweenTheCalibratedVolumes()
    {
        audio.PlayChainRattle(0f);
        Assert.AreEqual(audio.ChainRattleMinVolume, Voice().volume, 1e-3f, "un roce suena al mínimo");

        audio.PlayChainRattle(1f);
        Assert.AreEqual(audio.ChainRattleMaxVolume, Voice().volume, 1e-3f, "un movimiento brusco al máximo");

        audio.PlayChainRattle(0.5f);
        Assert.AreEqual((audio.ChainRattleMinVolume + audio.ChainRattleMaxVolume) / 2f, Voice().volume, 1e-3f);

        audio.PlayChainRattle(5f);
        Assert.AreEqual(audio.ChainRattleMaxVolume, Voice().volume, 1e-3f, "la intensidad se recorta a 1");

        audio.PlayChainRattle(-3f);
        Assert.AreEqual(audio.ChainRattleMinVolume, Voice().volume, 1e-3f, "y a 0 por abajo");
    }

    [Test]
    public void Scenario4_TheChainSitsAboveTheEngine_BelowTheAlerts()
    {
        Assert.AreEqual(0.65f, audio.ChainRattleMinVolume, 1e-3f);
        Assert.AreEqual(0.75f, audio.ChainRattleMaxVolume, 1e-3f);
        Assert.Greater(audio.ChainRattleMinVolume, audio.EngineVolume, "por encima del motor");
        Assert.Greater(audio.ChainRattleMinVolume, audio.AmbientVolume, "por encima del ambiente");
        Assert.Less(audio.ChainRattleMaxVolume, audio.AlarmVolume, "sin tapar la alarma");
        Assert.Less(audio.ChainRattleMaxVolume, audio.MonsterDeathVolume, "sin tapar la muerte");
        Assert.Less(audio.ChainRattleMaxVolume, ReadVolume("impactVolume"), "por debajo del impacto");
    }

    [Test]
    public void WithoutTheDesignClips_ItStaysSilent_InsteadOfSynthesizing()
    {
        Assign(audio, "chainRattleClip1", null);
        Assign(audio, "chainRattleClip2", null);

        Assert.DoesNotThrow(() => audio.PlayChainRattle(1f));
        AudioSource voice = Voice();
        Assert.IsFalse(voice != null && voice.isPlaying,
            "sin clip del diseño no se inventa un sustituto");
    }

    [Test]
    public void ChainRattleSource_RoutesToTheSfxGroup()
    {
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Scripts/Audio/Resources/RoverAudioMixer.mixer");
        Assert.IsNotNull(mixer, "falta el mixer del proyecto");
        AudioMixerGroup[] groups = mixer.FindMatchingGroups("SFX");
        Assert.Greater(groups.Length, 0, "el mixer debe tener un grupo SFX");
        AssignGroup(audio, groups[0]);

        audio.PlayChainRattle(1f);

        Assert.AreEqual(groups[0], Voice().outputAudioMixerGroup, "la cadena va al grupo SFX");
    }

    [Test]
    public void SampleScene_HasBothClips_AndTheCalibratedVolumes()
    {
        string sceneYaml = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");

        foreach (string path in BothPaths())
        {
            string guid = AssetDatabase.AssetPathToGUID(path);
            Assert.AreNotEqual(string.Empty, guid, "clip sin .meta: " + path);

            string field = path == ChainRattleInstaller.Chain1ClipPath ? "chainRattleClip1:" : "chainRattleClip2:";
            Assert.That(sceneYaml, Does.Contain(field + " {fileID: 8300000, guid: " + guid),
                field + " sin asignar en SampleScene");
        }

        Assert.That(sceneYaml, Does.Contain("chainRattleMinVolume: 0.65"), "el mínimo debe quedar en 0.65");
        Assert.That(sceneYaml, Does.Contain("chainRattleMaxVolume: 0.75"), "el máximo debe quedar en 0.75");
    }

    // ── Escenario de pruebas ──────────────────────────────────────────────

    private GameObject rig;
    private CabinAudioController audio;

    [SetUp]
    public void SetUp()
    {
        ClearSingleton();
        rig = new GameObject("Audio_S6-03_Test");
        audio = rig.AddComponent<CabinAudioController>();
        // En EditMode AddComponent no ejecuta Awake: sin esto no hay Instance ni fuentes.
        typeof(CabinAudioController)
            .GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(audio, null);
        Assign(audio, "chainRattleClip1", Load(ChainRattleInstaller.Chain1ClipPath));
        Assign(audio, "chainRattleClip2", Load(ChainRattleInstaller.Chain2ClipPath));
    }

    [TearDown]
    public void TearDown()
    {
        ClearSingleton();
        if (rig != null) Object.DestroyImmediate(rig);
    }

    private static void ClearSingleton() =>
        typeof(CabinAudioController)
            .GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .SetValue(null, null);

    private static void Assign(CabinAudioController controller, string field, AudioClip clip)
    {
        var serialized = new SerializedObject(controller);
        serialized.FindProperty(field).objectReferenceValue = clip;
        serialized.ApplyModifiedProperties();
    }

    private static void AssignGroup(CabinAudioController controller, AudioMixerGroup group)
    {
        var serialized = new SerializedObject(controller);
        serialized.FindProperty("sfxGroup").objectReferenceValue = group;
        serialized.ApplyModifiedProperties();
    }

    private static AudioSource Voice() =>
        (AudioSource)typeof(CabinAudioController)
            .GetField("chainRattleSource", System.Reflection.BindingFlags.Instance |
                                           System.Reflection.BindingFlags.NonPublic)
            .GetValue(CabinAudioController.Instance);

    private static float ReadVolume(string field) =>
        (float)typeof(CabinAudioController)
            .GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .GetValue(CabinAudioController.Instance);

    private static int CountSourcesWithClip(CabinAudioController controller, AudioClip clip)
    {
        int count = 0;
        foreach (AudioSource source in controller.GetComponents<AudioSource>())
            if (source.clip == clip) count++;
        return count;
    }
```

Mueve las utilidades `BothPaths`, `Load` y `AssertClip` creadas en Task 1 al final del archivo junto a estas; no las dupliques.

- [ ] **Step 2: Corre el test y verifica que falla**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "ChainRattleAudioTests"`
Expected: FAIL — `CabinAudioController` no declara `PlayChainRattle` (error de compilación).

- [ ] **Step 3: Implementa la voz en `CabinAudioController`**

Añade el bloque de campos después del de «Efectos de terreno (S4-05)», con el mismo estilo documentado del proyecto:

```csharp
[Header("Cadena del foco colgante (S6-03)")]
[Tooltip("Tintineos del diseño (GDD § 12, «Chain Rattle Effect»). Se alternan tintineo a tintineo.")]
[SerializeField] private AudioClip chainRattleClip1;
[SerializeField] private AudioClip chainRattleClip2;
[Tooltip("Fuente del tintineo. Vacía: se crea una al arrancar, para no tener que tocar la escena.")]
[SerializeField] private AudioSource chainRattleSource;
[Tooltip("Volumen del tintineo más leve: por encima del motor (0.60) y por debajo de los avisos.")]
[SerializeField, Range(0f, 1f)] private float chainRattleMinVolume = 0.65f;
[Tooltip("Volumen del tintineo con el foco meciéndose con fuerza: por debajo del impacto (0.80) y de la alarma (0.85).")]
[SerializeField, Range(0f, 1f)] private float chainRattleMaxVolume = 0.75f;
```

y, junto a las demás propiedades de volumen:

```csharp
/// <summary>Volumen del tintineo leve (S6-03): por encima del motor y del ambiente.</summary>
public float ChainRattleMinVolume => chainRattleMinVolume;

/// <summary>Volumen del tintineo con movimiento brusco (S6-03): por debajo del impacto y de los avisos críticos.</summary>
public float ChainRattleMaxVolume => chainRattleMaxVolume;

/// <summary>
/// Tintineo de la cadena del foco colgante (S6-03, GDD § 12). Lo dispara el movimiento del foco, no un
/// temporizador (Regla 1); <paramref name="intensity"/> (0 = roce, 1 = movimiento brusco) elige el
/// volumen entre <see cref="ChainRattleMinVolume"/> y <see cref="ChainRattleMaxVolume"/>.
///
/// Va en su propia voz y no por <see cref="PlaySFX"/>: un <c>PlayOneShot</c> de la fuente compartida
/// mezcla voces y no se puede cortar, así que dos tintineos seguidos se encimarían. Con voz propia, el
/// siguiente reutiliza la voz y la alternancia de clips se oye limpia.
///
/// Es siempre un one-shot (<c>loop = false</c>): la cadena no es un bucle de ambiente (Regla 2). Sin
/// clips del diseño no suena nada —no se sintetiza un sustituto—, porque un silencio deja visible el
/// fallo de importación.
/// </summary>
public void PlayChainRattle(float intensity)
{
    EnsureChainRattleSource();
    if (chainRattleSource == null)
    {
        return;
    }

    AudioClip next = NextChainRattleClip();
    if (next == null)
    {
        return;
    }

    chainRattleSource.Stop();
    chainRattleSource.clip = next;
    chainRattleSource.loop = false;
    chainRattleSource.volume = Mathf.Lerp(chainRattleMinVolume, chainRattleMaxVolume, Mathf.Clamp01(intensity));
    chainRattleSource.Play();
}

/// <summary>
/// Clip del próximo tintineo (S6-03): alterna los dos del diseño empezando siempre por el primero, de
/// modo que dos balanceos seguidos no suenan igual y el orden es el mismo en cada partida. Con uno solo
/// asignado se repite ese, en vez de alternar hacia el vacío.
/// </summary>
private AudioClip NextChainRattleClip()
{
    if (chainRattleClip1 == null)
    {
        return chainRattleClip2;
    }

    if (chainRattleClip2 == null)
    {
        return chainRattleClip1;
    }

    return (chainRattlePlayed++ % 2 == 0) ? chainRattleClip1 : chainRattleClip2;
}

private int chainRattlePlayed;   // S6-03: cuántos tintineos van, para alternar los dos clips
```

El `EnsureChainRattleSource()` sigue el patrón de `EnsureImpactSource`: crea el `AudioSource` si falta y llama `SetupSource(chainRattleSource, sfxGroup, false)`. Es idempotente y nunca edita el YAML de la escena.

- [ ] **Step 4: Añade `InstallInScene` / `InstallInSampleScene` al instalador**

Copia la forma de `ImpactClipInstaller`: `InstallInSampleScene()` llama `ConfigureClips()`, guarda la escena si el usuario quiere, abre `Assets/Scenes/SampleScene.unity` en `Single`, llama `InstallInScene(scene)`, `MarkSceneDirty` + `SaveScene`. `InstallInScene(Scene)` carga los dos clips con `AssetDatabase.LoadAssetAtPath<AudioClip>`, busca `Object.FindFirstObjectByType<CabinAudioController>()`, asigna `chainRattleClip1`, `chainRattleClip2`, `chainRattleMinVolume` (0.65) y `chainRattleMaxVolume` (0.75) por `SerializedObject`, aplica y `EditorUtility.SetDirty`. Si falta un clip o el controlador, `Debug.LogError` y devuelve `null` sin tocar la escena. `<MenuItem(".../Instalar cadena del foco en SampleScene")>`.

- [ ] **Step 5: Corre el instalador y verifica la asignación**

Cierra el editor si está abierto: batchmode necesita el lock del proyecto.

```bash
pgrep -fl "Unity.app/Contents/MacOS/Unity"    # esperado: vacío
"/Applications/Unity/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath "$HOME/Rover Dive" \
  -executeMethod ChainRattleInstaller.InstallInSampleScene -quit -logFile "$TMPDIR/s603-install.log"
grep -n "chainRattleClip1:\|chainRattleClip2:\|chainRattleMinVolume\|chainRattleMaxVolume" \
  "Assets/Scenes/SampleScene.unity"
# esperado: dos GUIDs (no fileID: 0), 0.5 y 0.7
```

- [ ] **Step 6: Corre el test y verifica que pasa**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "ChainRattleAudioTests"`
Expected: PASS (los 11 tests de Tasks 1 y 2).

- [ ] **Step 7: Commit**

```bash
# Cualquier corrida batchmode reescribe .mat/.prefab/.unity que no tocó. Revisa `git status --short`
# y restaura SOLO esos archivos ajenos (git checkout -- <ruta exacta>); nunca los de esta HU.
git add Assets/Scripts/Audio/CabinAudioController.cs Assets/Scripts/Editor/ChainRattleInstaller.cs \
        Assets/Tests/Editor/ChainRattleAudioTests.cs Assets/Scenes/SampleScene.unity
git commit -m "feat(S6-03): voz de la cadena en el controlador de audio, instalada y balanceada"
```

---

### Task 3: El disparo por el movimiento del foco

**Files:**
- Modify: `Assets/Scripts/Vehicle/HangingLamp.cs` (propiedad `SwingAngle`, lectura en `Tick`; componente en `CreatePlaceholder`)
- Create: `Assets/Scripts/Audio/HangingLampRattle.cs` (+ `.meta`)
- Test: `Assets/Tests/Editor/ChainRattleAudioTests.cs`

**Interfaces:**
- Consumes: `CabinAudioController.PlayChainRattle(float intensity)` (Task 2); `HangingLamp.LampRigidbody`, `HangingLamp.Tick(float)` y el campo privado `vehicleBody` que ya existen.
- Produces:
  - `public float HangingLamp.SwingAngle { get; }` — grados de balanceo medidos dentro de la cabina.
  - `public Rigidbody HangingLamp.VehicleBody { get; }` — lectura del cuerpo del vehículo (ya existe el campo privado).
  - `public class HangingLampRattle : MonoBehaviour` con `Tick(float dt)`, `Configure(HangingLamp lamp)`, `SwingAngleSource { get; set; }` (`Func<float>`, inyección para pruebas), `RattlesFired { get; }` y `LastIntensity { get; }`.
  - `HangingLamp.CreatePlaceholder(...)` deja el foco con su `HangingLampRattle` ya enganchado.

- [ ] **Step 1: Escribe los tests que fallan (disparo, silencio, intensidad, cadencia, degradación)**

Añade al final del archivo, después de las utilidades de Task 2 (en C# el orden no importa, pero así el archivo queda legible):

```csharp
    // ── Task 3: el disparo por el movimiento del foco ─────────────────────

    [Test]
    public void FirstTick_DoesNotRattle()
    {
        HangingLampRattle rattle = NewRattle(() => 9f);   // el foco ya arranca inclinado

        rattle.Tick(Dt);

        Assert.AreEqual(0, rattle.RattlesFired, "la inclinación de partida no es un movimiento");
        Object.DestroyImmediate(rattle.gameObject);
    }

    [Test]
    public void Scenario1_IdleLamp_StaysSilent()
    {
        HangingLampRattle rattle = NewRattle(() => 0f);

        for (int i = 0; i < 250; i++) rattle.Tick(Dt);   // 5 s quieto

        Assert.AreEqual(0, rattle.RattlesFired, "sin movimiento no hay tintineo (Regla 2)");
        Object.DestroyImmediate(rattle.gameObject);
    }

    [Test]
    public void Scenario1_ABrake_MakesTheChainRattle()
    {
        HangingLamp lamp = NewLamp(out Rigidbody vehicle);
        HangingLampRattle rattle = lamp.GetComponent<HangingLampRattle>();

        Cruise(vehicle, lamp, rattle, 5f, 150);
        int before = rattle.RattlesFired;
        vehicle.linearVelocity = Vector3.zero;
        for (int i = 0; i < 100; i++) Advance(lamp, rattle);   // 2 s frenando

        Assert.Greater(rattle.RattlesFired, before, "frenar mece el foco y tintinea la cadena");
        Assert.IsFalse(Voice().loop, "sigue siendo un one-shot");
        Assert.That(Voice().clip, Is.EqualTo(Load(ChainRattleInstaller.Chain1ClipPath)).Or
            .EqualTo(Load(ChainRattleInstaller.Chain2ClipPath)), "suena un clip del diseño");

        DestroyLamp(lamp, vehicle);
    }

    [Test]
    public void Scenario2_LampThatSettles_StopsRattling()
    {
        HangingLamp lamp = NewLamp(out Rigidbody vehicle);
        HangingLampRattle rattle = lamp.GetComponent<HangingLampRattle>();

        Cruise(vehicle, lamp, rattle, 5f, 150);
        vehicle.linearVelocity = Vector3.zero;

        // Deja que el foco se asiente: mientras se mece puede seguir tintineando.
        int quiet = 0;
        for (int i = 0; i < 2000 && quiet < 50; i++)
        {
            int before = rattle.RattlesFired;
            Advance(lamp, rattle);
            quiet = rattle.RattlesFired == before ? quiet + 1 : 0;
        }
        Assert.GreaterOrEqual(quiet, 50, "el foco debe terminar de asentarse");

        int settled = rattle.RattlesFired;
        for (int i = 0; i < 300; i++) Advance(lamp, rattle);   // 6 s más, quieto
        Assert.AreEqual(settled, rattle.RattlesFired,
            "detenido y quieto no vuelve a sonar: es reacción al movimiento, no un bucle");

        DestroyLamp(lamp, vehicle);
    }

    [Test]
    public void Scenario3_SteadyCruise_DoesNotBecomeConstant()
    {
        HangingLamp lamp = NewLamp(out Rigidbody vehicle);
        HangingLampRattle rattle = lamp.GetComponent<HangingLampRattle>();

        Cruise(vehicle, lamp, rattle, 5f, 150);        // llega a 5 m/s y se acomoda
        int afterRamp = rattle.RattlesFired;
        Cruise(vehicle, lamp, rattle, 5f, 500);        // 10 s de crucero sostenido

        Assert.AreEqual(afterRamp, rattle.RattlesFired,
            "a velocidad constante el temblor del motor no puede convertir la cadena en un bucle");

        DestroyLamp(lamp, vehicle);
    }

    [Test]
    public void Scenario3_HarderSwing_RattlesLouder()
    {
        float soft = RattleVolumeForAmplitude(18f);
        float hard = RattleVolumeForAmplitude(32f);

        Assert.Greater(hard, soft, "el tintineo acompaña la intensidad del movimiento");
        Assert.LessOrEqual(hard, audio.ChainRattleMaxVolume + 1e-3f, "sin pasar el techo de la banda");
    }

    [Test]
    public void Cooldown_GatesRattlesCloserThanTheClip()
    {
        float angle = 0f;
        HangingLampRattle rattle = NewRattle(() => angle);

        var fireTimes = new System.Collections.Generic.List<float>();
        float clock = 0f;
        int last = 0;

        // Balanceos encadenados cada 1.4 s durante 10 s (0.6 s fuera del centro, 0.8 s de vuelta):
        // sin cadencia, cada flanco dispararía y dos tintineos se encimarían.
        for (int i = 0; i < 500; i++)
        {
            angle = (i % 70) < 30 ? 20f : 0f;
            rattle.Tick(Dt);
            clock += Dt;
            if (rattle.RattlesFired > last)
            {
                fireTimes.Add(clock);
                last = rattle.RattlesFired;
            }
        }

        Assert.GreaterOrEqual(fireTimes.Count, 3, "la prueba necesita varios tintineos");
        for (int i = 1; i < fireTimes.Count; i++)
        {
            Assert.GreaterOrEqual(fireTimes[i] - fireTimes[i - 1], 0.8f - Dt,
                "la cadencia impide que dos tintineos se encimen");
        }

        Object.DestroyImmediate(rattle.gameObject);
    }

    [Test]
    public void SwingAngle_MeasuresTheLampInsideTheCabin_NotTheTerrain()
    {
        HangingLamp lamp = NewLamp(out Rigidbody vehicle);
        HangingLampRattle rattle = lamp.GetComponent<HangingLampRattle>();

        for (int i = 0; i < 100; i++) Advance(lamp, rattle);
        Assert.Less(lamp.SwingAngle, 2f, "el foco centrado no tiene balanceo");

        Cruise(vehicle, lamp, rattle, 5f, 150);
        float max = 0f;
        vehicle.linearVelocity = Vector3.zero;
        for (int i = 0; i < 60; i++)
        {
            Advance(lamp, rattle);
            max = Mathf.Max(max, lamp.SwingAngle);
        }
        Assert.Greater(max, 5f, "frenando, el foco se adelanta dentro de la cabina");

        DestroyLamp(lamp, vehicle);
    }

    [Test]
    public void WithoutTheAudioController_TickingTheLamp_DoesNotThrow()
    {
        ClearSingleton();
        HangingLamp lamp = NewLamp(out Rigidbody vehicle);
        HangingLampRattle rattle = lamp.GetComponent<HangingLampRattle>();

        Cruise(vehicle, lamp, rattle, 5f, 150);
        vehicle.linearVelocity = Vector3.zero;

        Assert.DoesNotThrow(() =>
        {
            for (int i = 0; i < 100; i++) Advance(lamp, rattle);
        }, "sin audio en escena la partida sigue corriendo");
        Assert.Greater(rattle.RattlesFired, 0, "el foco sigue decidiendo sus tintineos");

        DestroyLamp(lamp, vehicle);
    }

    // ── Rig de pruebas (mismo patrón que HangingLampTests) ────────────────

    private static HangingLamp NewLamp(out Rigidbody vehicle)
    {
        var go = new GameObject("Rover_S6-03_Test");
        go.transform.position = new Vector3(0f, 10f, 0f);
        vehicle = go.AddComponent<Rigidbody>();
        vehicle.useGravity = false;
        vehicle.mass = 800f;
        return HangingLamp.CreatePlaceholder(vehicle, go.transform.position + Vector3.up * 2f, 0.5f);
    }

    private static HangingLampRattle NewRattle(System.Func<float> angle)
    {
        var go = new GameObject("Rattle_S6-03_Test");
        HangingLampRattle rattle = go.AddComponent<HangingLampRattle>();
        rattle.SwingAngleSource = angle;
        return rattle;
    }

    private float RattleVolumeForAmplitude(float amplitude)
    {
        float angle = 0f;
        HangingLampRattle rattle = NewRattle(() => angle);
        for (int i = 0; i < 40; i++) rattle.Tick(Dt);
        angle = amplitude;
        for (int i = 0; i < 40; i++) rattle.Tick(Dt);

        Assert.AreEqual(1, rattle.RattlesFired, "la prueba necesita exactamente un tintineo");
        float volume = Voice().volume;
        Object.DestroyImmediate(rattle.gameObject);
        return volume;
    }

    private static void Cruise(Rigidbody vehicle, HangingLamp lamp, HangingLampRattle rattle,
        float metersPerSecond, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            vehicle.linearVelocity = new Vector3(0f, 0f, metersPerSecond);
            vehicle.position += vehicle.linearVelocity * Dt;
            Advance(lamp, rattle);
        }
    }

    private static void Advance(HangingLamp lamp, HangingLampRattle rattle)
    {
        lamp.Tick(Dt);
        Physics.Simulate(Dt);
        rattle.Tick(Dt);
    }

    private static void DestroyLamp(HangingLamp lamp, Rigidbody vehicle)
    {
        if (lamp != null && lamp.LampBody != null) Object.DestroyImmediate(lamp.LampBody.gameObject);
        if (vehicle != null) Object.DestroyImmediate(vehicle.gameObject);
    }
```

Y en el `[SetUp]` de Task 2 añade la simulación por script, guardando el estado en `[TearDown]` (como `HangingLampTests`):

```csharp
    private SimulationMode prevMode;
    private Vector3 prevGravity;

    // ... dentro de SetUp, antes de crear el controlador:
    prevMode = Physics.simulationMode;
    prevGravity = Physics.gravity;
    Physics.simulationMode = SimulationMode.Script;
    Physics.gravity = new Vector3(0f, -9.81f, 0f);

    // ... al inicio de TearDown:
    Physics.simulationMode = prevMode;
    Physics.gravity = prevGravity;
```

- [ ] **Step 2: Corre el test y verifica que falla**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "ChainRattleAudioTests"`
Expected: FAIL — `HangingLamp` no declara `SwingAngle` y `HangingLampRattle` no existe (errores de compilación).

- [ ] **Step 3: Añade `SwingAngle` y `VehicleBody` a `HangingLamp`**

Junto a las demás propiedades públicas:

```csharp
public Rigidbody VehicleBody => vehicleBody;

/// <summary>
/// Ángulo de balanceo actual del foco respecto a la vertical de la cabina (grados), leído de la geometría
/// del péndulo: la dirección del anclaje al centro de masas. Es solo lectura —no aplica fuerzas ni cambia
/// el movimiento (Regla 4)— y sirve para que el sonido de la cadena siga el mece real.
/// </summary>
public float SwingAngle { get; private set; }
```

En `Tick(float dt)`, justo después de `mount.MoveRotation(transform.rotation);` y **antes** del `return` de `holdWeight`:

```csharp
Vector3 hang = lampRb.worldCenterOfMass - transform.position;
Vector3 local = vehicleBody.transform.InverseTransformVector(hang);
SwingAngle = Mathf.Atan2(new Vector2(local.x, local.z).magnitude, Mathf.Max(0.01f, -local.y)) * Mathf.Rad2Deg;
```

Importante: la inclinación por pendiente también la mide, pero el disparador usa su **cambio** (excursión), así que un foco ladeado y quieto en una pendiente no tintinea.

- [ ] **Step 4: Implementa `HangingLampRattle`**

```csharp
using UnityEngine;

/// <summary>
/// S6-03 — El tintineo de la cadena del foco colgante. Lee el balanceo real del foco
/// (<see cref="HangingLamp.SwingAngle"/>) y dispara el sonido de la cadena cuando el foco se mece; nunca
/// por temporizador (Regla 1) y nunca en bucle (Regla 2). No aplica fuerzas: no cambia la física (Regla 4).
///
/// La señal que dispara no es el ángulo sino su <b>excursión</b>: la diferencia entre una media rápida y
/// una lenta del ángulo. Un foco ladeado y quieto —en una pendiente, o inclinado por la marcha— da
/// excursión cero; el temblor del motor, que oscila pocos grados a 7 Hz, se promedia y tampoco la levanta.
/// Lo que sí la levanta es un cambio real del equilibrio: acelerar, frenar, girar, entrar en pendiente.
/// </summary>
[DisallowMultipleComponent]
public class HangingLampRattle : MonoBehaviour
{
    [Tooltip("Foco a escuchar. Vacío: se busca en el mismo GameObject o en los padres.")]
    [SerializeField] private HangingLamp lamp;

    [Header("Disparo")]
    [Tooltip("Excursión (grados) que arma un tintineo. Medido: el crucero sostenido y el foco asentado quedan por debajo.")]
    [SerializeField, Min(0.1f)] private float thresholdDegrees = 9f;

    [Tooltip("Excursión (grados) de un movimiento brusco: a partir de aquí la intensidad es 1.")]
    [SerializeField, Min(0.1f)] private float fullDegrees = 25f;

    [Tooltip("Por debajo de esta excursión el detector vuelve a armarse (histéresis).")]
    [SerializeField, Min(0f)] private float releaseDegrees = 4.5f;

    [Tooltip("Segundos que se espera para capturar el pico de la excursión antes de disparar.")]
    [SerializeField, Min(0f)] private float holdSeconds = 0.2f;

    [Tooltip("Cadencia máxima: segundos mínimos entre dos tintineos. Igual a la duración del clip.")]
    [SerializeField, Min(0f)] private float cooldownSeconds = 0.8f;

    [Header("Filtros")]
    [Tooltip("Constante de tiempo de la media rápida (s): sigue el balanceo.")]
    [SerializeField, Min(0.01f)] private float fastSeconds = 0.06f;

    [Tooltip("Constante de tiempo de la media lenta (s): estima el reposo hacia el que vuelve el foco.")]
    [SerializeField, Min(0.01f)] private float slowSeconds = 0.45f;

    private float fast, slow, cooldown, held, peak;
    private bool tracking, initialized;

    /// <summary>Cuántos tintineos ha disparado el foco (lectura para pruebas y calibración).</summary>
    public int RattlesFired { get; private set; }

    /// <summary>Intensidad (0..1) del último tintineo disparado.</summary>
    public float LastIntensity { get; private set; }

    /// <summary>Ángulo de balanceo inyectable en pruebas. Vacío: lee <see cref="HangingLamp.SwingAngle"/>.</summary>
    public System.Func<float> SwingAngleSource { get; set; }

    /// <summary>Vincula el foco (lo usa la fábrica del foco y las pruebas).</summary>
    public void Configure(HangingLamp target) => lamp = target;

    private void Awake()
    {
        if (lamp == null)
            lamp = GetComponent<HangingLamp>() ?? GetComponentInParent<HangingLamp>();
    }

    private void FixedUpdate() => Tick(Time.fixedDeltaTime);

    /// <summary>
    /// Un paso del detector. Lo llama <see cref="FixedUpdate"/>; las pruebas de edición lo invocan a mano
    /// porque en EditMode no corre el bucle de física.
    /// </summary>
    public void Tick(float dt)
    {
        if (dt <= 0f) return;

        float angle = CurrentAngle();
        if (!initialized)
        {
            // La inclinación con la que arranca el foco no es un movimiento: se toma como reposo.
            initialized = true;
            fast = slow = angle;
            return;
        }

        fast = Mathf.Lerp(fast, angle, 1f - Mathf.Exp(-dt / fastSeconds));
        slow = Mathf.Lerp(slow, angle, 1f - Mathf.Exp(-dt / slowSeconds));
        cooldown = Mathf.Max(0f, cooldown - dt);

        float excursion = Mathf.Abs(fast - slow);
        if (excursion < releaseDegrees) tracking = false;

        if (!tracking && excursion > thresholdDegrees)
        {
            tracking = true;
            peak = excursion;
            held = 0f;
        }

        if (!tracking) return;

        // Se sostiene la excursión para disparar con el pico del balanceo, no con su primer roce.
        peak = Mathf.Max(peak, excursion);
        held += dt;
        if (held < holdSeconds) return;

        tracking = false;
        if (cooldown > 0f) return;   // la cadencia manda: este movimiento no tintinea

        LastIntensity = Mathf.Clamp01((peak - thresholdDegrees) / Mathf.Max(0.1f, fullDegrees - thresholdDegrees));
        RattlesFired++;
        cooldown = cooldownSeconds;

        CabinAudioController audio = CabinAudioController.Instance;
        if (audio != null)
            audio.PlayChainRattle(LastIntensity);
    }

    private float CurrentAngle()
    {
        if (SwingAngleSource != null) return SwingAngleSource();
        return lamp != null ? lamp.SwingAngle : 0f;
    }
}
```

- [ ] **Step 5: Engancha el disparador en la fábrica del foco**

Al final de `HangingLamp.CreatePlaceholder`, después de `lamp.Configure(...)`:

```csharp
// La cadena suena con el mece del foco (S6-03); el disparador vive con el ancla y muere con ella.
anchor.AddComponent<HangingLampRattle>().Configure(lamp);
```

- [ ] **Step 6: Corre el test y verifica que pasa**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "ChainRattleAudioTests"`
Expected: PASS (los 21 tests del archivo).

La revisión de rama añadió tres pruebas que discriminan de verdad: `ReviewFocus2_LampLeaningSteady_StaysSilent`
(8 s ladeado a 18° → 0 tintineos, que fallaría con un detector por ángulo), `FirstTick_DoesNotRattle` endurecido
(40° inicial, 15 ticks) y `EveryRattleReusesOneVoice_ItNeverStacks` contando `AudioSource` en el controlador.

- [ ] **Step 7: Verifica en Play Mode los cuatro escenarios**

Abre el editor, entra en Play en `SampleScene` y usa el foco que construye la cabina de pruebas:

1. **Suena al mecerse:** desde la palanca, sube de N a 1 y acelera; al frenar con la palanca, el foco se adelanta y **tintinea** (Escenario 1).
2. **Deja de sonar al detenerse:** para el vehículo y espera: el foco se asienta en ~2 s con sus últimos tintineos y luego **silencio total**; no queda nada sonando (Escenario 2).
3. **Acompaña la intensidad:** crucero suave y constante → sin tintineo; un frenazo o un giro brusco → uno o dos tintineos más fuertes. Entrar en una pendiente → tintinea al cambiar de inclinación y luego calla (Escenario 3).
4. **No tapa lo demás:** con el motor encendido y un aviso crítico sonando (pon el oxígeno al 20 %), el tintineo se oye **por encima del motor** y **por debajo de la alarma** (Escenario 4).

- [ ] **Step 8: Commit**

```bash
cd "$HOME/Rover Dive"
git status --short   # restaura solo archivos ajenos que haya reescrito batchmode
git add Assets/Scripts/Vehicle/HangingLamp.cs Assets/Scripts/Audio/HangingLampRattle.cs \
        Assets/Scripts/Audio/HangingLampRattle.cs.meta Assets/Tests/Editor/ChainRattleAudioTests.cs
git commit -m "feat(S6-03): la cadena tintinea con el mece del foco, con intensidad y cadencia"
```

---

## Verificación final

```bash
bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh \
  "$HOME/Rover Dive" "ChainRattleAudioTests|HangingLampTests|ImpactAudioTests|AlarmAudioTests"
```

Expected: PASS los cuatro archivos, `total = base + 21` sobre `ChainRattleAudioTests` y sin regresiones en `HangingLampTests` (la física del foco no cambió). Antes de atribuir un fallo a esta HU, córrelo también sobre el merge-base en un worktree desechable y compara **nombres** de fallos, no conteos.

Y en `docs/audio-levels-reference.md`, la fila de la cadena queda en la escalera: ambiente 0.45 < motor 0.60 < música de aviso 0.65 = **cadena mín. 0.65** < interfaz 0.70 < **cadena máx. 0.75** < impacto 0.80 < alarma 0.85 < muerte 1.00.